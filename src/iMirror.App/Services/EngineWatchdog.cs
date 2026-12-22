using iMirror.App.Native;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace iMirror.App.Services;

/// <summary>
/// Embedding ties our input queue to the engine's, so a hung engine can freeze our UI (§10.7). This watches from
/// a pool thread, which keeps running even when the UI is stuck.
/// </summary>
public sealed class EngineWatchdog(TimeProvider time, ILogger<EngineWatchdog> logger)
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
    private const int AllowedFailures = 2;

    /// <summary>Returns true when the window stopped responding, false when it closed normally.</summary>
    public Task<bool> WatchAsync(nint videoWindow, CancellationToken cancellationToken) =>
        Task.Run(() => PollAsync(new HWND(videoWindow), cancellationToken), cancellationToken);

    private async Task<bool> PollAsync(HWND window, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        int failures = 0;
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            if (WindowProbe.IsResponding(window))
            {
                failures = 0;
                continue;
            }

            if (!PInvoke.IsWindow(window)) return false;
            logger.LogWarning("Engine window did not respond ({Failures} of {AllowedFailures})", ++failures, AllowedFailures);
            if (failures == AllowedFailures) return true;
        }

        return false;
    }
}
