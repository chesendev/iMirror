using System.ComponentModel;
using System.Windows.Threading;
using iMirror.App.Views;
using iMirror.Core.Engine;
using iMirror.Core.Layout;
using iMirror.Core.State;
using Microsoft.Extensions.Logging;

namespace iMirror.App.Services;

/// <summary>Follows the phone connection and puts its video window into the phone frame. Runs on the UI thread.</summary>
public sealed class VideoPresenter(
    UxPlayProcessService engine, VideoWindowLocator locator, WindowEmbedder embedder, EngineWatchdog watchdog,
    ChromeSync sync, HostWindow host, Dispatcher dispatcher, ILogger<VideoPresenter> logger) : IDisposable
{
    private CancellationTokenSource? connection;
    private int session;

    public void Start()
    {
        engine.StatusChanged += OnStatusChanged;
        engine.EngineEventReceived += OnEngineEvent;
        sync.HostResized += embedder.Fill;
        host.Closing += OnHostClosing;
    }

    public void Dispose()
    {
        engine.StatusChanged -= OnStatusChanged;
        engine.EngineEventReceived -= OnEngineEvent;
        sync.HostResized -= embedder.Fill;
        host.Closing -= OnHostClosing;
        connection?.Dispose();
    }

    private void OnStatusChanged(EngineStatus status) => dispatcher.InvokeAsync(() => FollowAsync(status));

    private void OnEngineEvent(EngineEvent engineEvent)
    {
        if (engineEvent is EngineEvent.VideoSizeChanged size)
            dispatcher.InvokeAsync(() => Turn(new VideoSize(size.Width, size.Height)));
    }

    private void Turn(VideoSize size)
    {
        // Without a connection the video is in its own window, so our frame keeps its idle shape.
        if (connection is not null) sync.SetVideoSize(size);
    }

    private async Task FollowAsync(EngineStatus status)
    {
        try
        {
            if (status.State is not (MirrorState.Connected or MirrorState.Streaming))
            {
                Release(engineIsGone: status.ProcessId == 0);
                sync.SetVideoSize(null);
                return;
            }

            if (connection is not null && session == status.Session) return;
            Release(engineIsGone: false);
            session = status.Session;
            connection = new CancellationTokenSource();
            CancellationToken token = connection.Token;
            nint window = await locator.FindAsync(status.ProcessId, token);
            token.ThrowIfCancellationRequested();
            bool embedded = window != 0 && embedder.TryEmbed(window, sync.HostHandle);
            engine.ReportWindow(status.Session, embedded ? Signal.Embedded : Signal.EmbedTimeout);
            if (embedded) _ = WatchAsync(window, status.Session, token);
        }
        catch (OperationCanceledException)
        {
            // The phone left first.
        }
        catch (Exception exception)
        {
            // Nobody awaits this method, so without this the failure would be silent.
            logger.LogError(exception, "Showing the video failed");
            engine.ReportWindow(status.Session, Signal.EmbedTimeout);
        }
    }

    private async Task WatchAsync(nint window, int watchedSession, CancellationToken token)
    {
        try
        {
            // Stay off the UI thread: it may be the one that is stuck, and only killing the engine frees it.
            if (await watchdog.WatchAsync(window, token).ConfigureAwait(false))
                engine.ReportWindow(watchedSession, Signal.Watchdog);
        }
        catch (OperationCanceledException)
        {
            // The phone left or the app closes.
        }
    }

    private void Release(bool engineIsGone)
    {
        connection?.Cancel();
        connection?.Dispose();
        connection = null;
        if (engineIsGone) embedder.Forget();
        else if (!embedder.TryDetach()) KillHungEngine();
    }

    private void KillHungEngine()
    {
        logger.LogWarning("Engine window does not respond, stopping the engine");
        embedder.Forget();
        engine.KillEngine();
    }

    private void OnHostClosing(object? sender, CancelEventArgs e)
    {
        // Detach before the host is destroyed: destroying it would also destroy a window of another process.
        engine.StatusChanged -= OnStatusChanged;
        engine.EngineEventReceived -= OnEngineEvent;
        Release(engineIsGone: false);
    }
}
