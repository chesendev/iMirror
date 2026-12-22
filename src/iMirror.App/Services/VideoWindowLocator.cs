using System.Windows.Threading;
using iMirror.App.Native;
using iMirror.Core.Engine;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace iMirror.App.Services;

/// <summary>Waits for the engine's video window. Call it on the UI thread, which delivers the window events.</summary>
public sealed class VideoWindowLocator(TimeProvider time, ILogger<VideoWindowLocator> logger)
{
    // Recorded in F0.5 for the pinned engine.
    private const string VideoWindowClass = "GSTD3D11";
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>Returns the window handle, or 0 when none appeared in time.</summary>
    public async Task<nint> FindAsync(int processId, CancellationToken cancellationToken)
    {
        long start = time.GetTimestamp();
        var filter = new VideoWindowFilter((uint)processId, VideoWindowClass);
        var found = new TaskCompletionSource<nint>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Check(HWND window)
        {
            if (filter.Evaluate(Describe(window)) == VideoWindowMatch.Match) found.TrySetResult(window);
        }

        // The hook reacts at once. Polling covers a window that appeared before the hook, or a missed event.
        using var hook = new WinEventHook((uint)processId, PInvoke.EVENT_OBJECT_CREATE, PInvoke.EVENT_OBJECT_SHOW,
            (_, window) => Check(window));
        var poll = new DispatcherTimer(DispatcherPriority.Send) { Interval = PollInterval };
        poll.Tick += (_, _) => CheckAll(Check);
        poll.Start();
        CheckAll(Check);
        try
        {
            nint window = await found.Task.WaitAsync(Timeout, time, cancellationToken);
            logger.LogInformation("Video window found {ElapsedMs} ms after the connection",
                (int)time.GetElapsedTime(start).TotalMilliseconds);
            return window;
        }
        catch (TimeoutException)
        {
            logger.LogWarning("No video window within {TimeoutSeconds} s", Timeout.TotalSeconds);
            return 0;
        }
        finally
        {
            poll.Stop();
        }
    }

    private static void CheckAll(Action<HWND> check)
    {
        WNDENUMPROC visit = (window, _) =>
        {
            check(window);
            return true;
        };
        PInvoke.EnumWindows(visit, 0);
        GC.KeepAlive(visit);
    }

    private static unsafe WindowCandidate Describe(HWND window)
    {
        uint processId;
        PInvoke.GetWindowThreadProcessId(window, &processId);
        Span<char> name = stackalloc char[256];
        int length;
        fixed (char* start = name) length = PInvoke.GetClassName(window, start, name.Length);
        return new WindowCandidate(window, processId, name[..length].ToString(), PInvoke.IsWindowVisible(window),
            PInvoke.GetAncestor(window, GET_ANCESTOR_FLAGS.GA_ROOT) == window);
    }
}
