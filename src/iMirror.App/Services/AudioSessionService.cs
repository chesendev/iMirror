using System.ComponentModel;
using System.Runtime.InteropServices;
using iMirror.App.ViewModels;
using iMirror.Core.State;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;

namespace iMirror.App.Services;

/// <summary>
/// Mutes only the engine in the Windows volume mixer. Its audio session appears when the phone first plays sound
/// and again after a reconnect or a change of output device, so the wanted state is applied to every new session.
/// </summary>
public sealed class AudioSessionService(
    MainViewModel viewModel, UxPlayProcessService engine, TimeProvider time, ILogger<AudioSessionService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private readonly SemaphoreSlim wake = new(0);
    // A session is set once. After that the user may still change it in the volume mixer.
    private readonly HashSet<string> applied = [];
    private bool? lastMuted;

    public override void Dispose()
    {
        base.Dispose();
        wake.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        viewModel.PropertyChanged += OnViewModelChanged;
        engine.StatusChanged += OnStatusChanged;
        try
        {
            while (true)
            {
                EngineStatus status = engine.Status;
                bool isPhoneThere = status.ProcessId != 0 && IsConnected(status);
                if (isPhoneThere) Apply((uint)status.ProcessId, viewModel.IsMuted);
                await WaitAsync(isPhoneThere ? PollInterval : Timeout.InfiniteTimeSpan, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        finally
        {
            viewModel.PropertyChanged -= OnViewModelChanged;
            engine.StatusChanged -= OnStatusChanged;
        }
    }

    // Advertising with a problem means the phone is connected but its video stayed in another window.
    private static bool IsConnected(EngineStatus status) => status.State is MirrorState.Connected or MirrorState.Streaming
        || (status.State == MirrorState.Advertising && status.Problem is not null);

    private async Task WaitAsync(TimeSpan delay, CancellationToken stoppingToken)
    {
        using var timeout = new CancellationTokenSource(delay, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeout.Token);
        try
        {
            await wake.WaitAsync(either.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            // Time for the next poll.
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsMuted)) wake.Release();
    }

    private void OnStatusChanged(EngineStatus status) => wake.Release();

    private void Apply(uint processId, bool muted)
    {
        if (lastMuted != muted) applied.Clear();
        lastMuted = muted;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            // The engine keeps the device it started with, so look beyond the current default one.
            foreach (MMDevice device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                using (device) ApplyOn(device, processId, muted);
            }
        }
        catch (COMException exception)
        {
            // Devices come and go while we look, for example when headphones are unplugged. The next poll retries.
            logger.LogDebug(exception, "Audio sessions could not be read");
        }
    }

    private void ApplyOn(MMDevice device, uint processId, bool muted)
    {
        SessionCollection sessions = device.AudioSessionManager.Sessions;
        for (int i = 0; i < sessions.Count; i++)
        {
            using AudioSessionControl session = sessions[i];
            if (session.GetProcessID != processId) continue;
            if (applied.Contains(session.GetSessionInstanceIdentifier)) continue;
            session.SimpleAudioVolume.Mute = muted;
            applied.Add(session.GetSessionInstanceIdentifier);
            logger.LogInformation("Engine sound muted: {IsMuted}", muted);
        }
    }
}
