using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Channels;
using iMirror.App.Native;
using iMirror.Core.Engine;
using iMirror.Core.State;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace iMirror.App.Services;

/// <param name="Problem">A sentence for the user when something needs attention, otherwise null.</param>
/// <param name="ProcessId">The running engine, or 0.</param>
/// <param name="Session">Counts phone connections, so late window results cannot touch a newer one.</param>
public sealed record EngineStatus(MirrorState State, string? Problem = null, int ProcessId = 0, int Session = 0);

/// <summary>
/// Runs the engine and restarts it after a crash. One loop owns the state machine and the parser, so output
/// from two streams, exits and user actions can never race.
/// </summary>
public sealed class UxPlayProcessService(
    EngineLocator locator, TimeProvider time, ILogger<UxPlayProcessService> logger) : BackgroundService
{
    private abstract record Message
    {
        public sealed record Line(int Run, string Text) : Message;
        public sealed record Exited(int Run, int Code) : Message;
        public sealed record Retry : Message;
        public sealed record WindowResult(int Session, Signal Signal) : Message;
    }

    private readonly Channel<Message> messages = Channel.CreateUnbounded<Message>(new() { SingleReader = true });
    private readonly long startedAt = time.GetTimestamp();
    private MirrorStateMachine machine = new(engineFound: true);
    private UxPlayLogParser parser = new();
    private volatile EngineProcess? engine;
    private int run;
    private int session;
    private string? problem;

    /// <summary>Raised on a background thread. View models marshal to the dispatcher.</summary>
    public event Action<EngineStatus>? StatusChanged;

    /// <summary>Raised on a background thread.</summary>
    public event Action<EngineEvent>? EngineEventReceived;

    public EngineStatus Status { get; private set; } = new(MirrorState.Starting);

    public void RequestRetry() => messages.Writer.TryWrite(new Message.Retry());

    /// <summary>For an engine that no longer responds. It restarts like after a crash. Safe from any thread.</summary>
    public void KillEngine() => engine?.Kill();

    /// <summary>Reports what happened to the video window of one phone connection.</summary>
    public void ReportWindow(int connection, Signal signal) =>
        messages.Writer.TryWrite(new Message.WindowResult(connection, signal));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var job = new JobObject();
        try
        {
            await StartEngineAsync(job).ConfigureAwait(false);
            while (true)
            {
                Message? message = await NextAsync(stoppingToken).ConfigureAwait(false);
                await HandleAsync(message, job).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        finally
        {
            await StopEngineAsync().ConfigureAwait(false);
            problem = null;
            Apply(Signal.Quit);
        }
    }

    /// <summary>Returns null when the restart delay has passed.</summary>
    private async Task<Message?> NextAsync(CancellationToken stoppingToken)
    {
        if (machine.Deadline is not { } deadline)
            return await messages.Reader.ReadAsync(stoppingToken).ConfigureAwait(false);

        TimeSpan wait = deadline - Now;
        if (wait <= TimeSpan.Zero) return null;
        using var delay = new CancellationTokenSource(wait, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, delay.Token);
        try
        {
            return await messages.Reader.ReadAsync(either.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task HandleAsync(Message? message, JobObject job)
    {
        switch (message)
        {
            case null:
                if (Apply(Signal.Tick) == MirrorState.Starting) await StartEngineAsync(job).ConfigureAwait(false);
                break;
            case Message.Retry when machine.State is MirrorState.EngineMissing or MirrorState.Error:
                await StartEngineAsync(job).ConfigureAwait(false);
                break;
            case Message.Line line when line.Run == run:
                HandleLine(line.Text);
                break;
            case Message.WindowResult result when result.Session == session:
                await HandleWindowResultAsync(result.Signal).ConfigureAwait(false);
                break;
            case Message.Exited exited when exited.Run == run:
                logger.LogWarning("Engine exited with code {ExitCode}", exited.Code);
                problem = "UxPlay stopped unexpectedly.";
                await StopEngineAsync().ConfigureAwait(false);
                Apply(Signal.Exit);
                break;
        }
    }

    private async Task HandleWindowResultAsync(Signal signal)
    {
        if (signal == Signal.Watchdog && machine.State == MirrorState.Streaming)
        {
            logger.LogWarning("Engine stopped responding and is restarted");
            problem = "UxPlay stopped responding.";
            await StopEngineAsync().ConfigureAwait(false);
        }

        if (signal == Signal.EmbedTimeout && machine.State == MirrorState.Connected)
            problem = "The video could not be placed in the phone frame, so it stays in its own window.";
        Apply(signal);
    }

    private void HandleLine(string text)
    {
        // Raw lines hold the phone's name and addresses, so only parsed events reach the log.
        if (parser.Parse(text) is not { } engineEvent) return;
        logger.LogInformation("Engine event {EngineEvent}", engineEvent);
        switch (engineEvent)
        {
            case EngineEvent.ServerReady:
                problem = null;
                Apply(Signal.Ready);
                break;
            case EngineEvent.ClientConnected:
                problem = null;
                session++;
                Apply(Signal.Connect);
                break;
            case EngineEvent.ClientDisconnected:
                problem = null;
                Apply(Signal.Disconnect);
                break;
            case EngineEvent.VideoSizeChanged:
                Apply(Signal.Resize);
                break;
        }

        EngineEventReceived?.Invoke(engineEvent);
    }

    private async Task StartEngineAsync(JobObject job)
    {
        await StopEngineAsync().ConfigureAwait(false);
        if (locator.Find() is not { } installation)
        {
            logger.LogWarning("Engine not found or incomplete");
            problem = "The UxPlay engine is missing or incomplete.";
            machine = new MirrorStateMachine(engineFound: false);
            Publish();
            return;
        }

        Apply(Signal.Retry);
        try
        {
            if (IsAnotherEngineRunning())
            {
                // It may be the user's own session, so never stop it. Its ports would clash with ours.
                logger.LogWarning("Another UxPlay process is already running");
                problem = "Another UxPlay is already running. Close it to continue.";
                Apply(Signal.Exit);
                return;
            }

            Directory.CreateDirectory(AppPaths.LocalData);
            int current = ++run;
            parser = new UxPlayLogParser();
            engine = EngineProcess.Start(installation, new UxPlayOptions(), job,
                line => messages.Writer.TryWrite(new Message.Line(current, line)),
                code => messages.Writer.TryWrite(new Message.Exited(current, code)));
            logger.LogInformation("Engine {EngineVersion} started with process ID {ProcessId}",
                installation.Version, engine.Id);
            Publish();
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Engine could not be started");
            problem = "UxPlay could not be started.";
            Apply(Signal.Exit);
        }
    }

    private async Task StopEngineAsync()
    {
        if (engine is null) return;
        run++; // Anything still queued from this process is now stale.
        EngineProcess stopping = engine;
        engine = null;
        await stopping.DisposeAsync().ConfigureAwait(false);
    }

    private static bool IsAnotherEngineRunning()
    {
        Process[] processes = Process.GetProcessesByName("uxplay");
        foreach (Process process in processes) process.Dispose();
        return processes.Length > 0;
    }

    private TimeSpan Now => time.GetElapsedTime(startedAt);

    private MirrorState Apply(Signal signal)
    {
        MirrorState state = machine.Apply(signal, Now);
        Publish();
        return state;
    }

    private void Publish()
    {
        var status = new EngineStatus(machine.State, problem, engine?.Id ?? 0, session);
        if (status == Status) return;
        if (status.State != Status.State) logger.LogInformation("State {MirrorState}", status.State);
        Status = status;
        StatusChanged?.Invoke(status);
    }
}
