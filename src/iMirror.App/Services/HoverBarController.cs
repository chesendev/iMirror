using System.Windows;
using System.Windows.Threading;
using iMirror.App.Views;
using iMirror.Core.Layout;
using Windows.Win32;

namespace iMirror.App.Services;

/// <summary>
/// Polls the cursor to show and hide the bar. Mouse events are no use here: the overlay is click-through and
/// the video window belongs to another process (§9.5).
/// </summary>
public sealed class HoverBarController : IDisposable
{
    private readonly HostWindow host;
    private readonly ChromeWindow chrome;
    private readonly ChromeSync sync;
    private readonly TimeProvider time;
    private readonly DispatcherTimer timer;
    private readonly long startedAt;
    private HoverState state = HoverState.Initial;

    public HoverBarController(HostWindow host, ChromeWindow chrome, ChromeSync sync, TimeProvider time)
    {
        this.host = host;
        this.chrome = chrome;
        this.sync = sync;
        this.time = time;
        startedAt = time.GetTimestamp();
        timer = new DispatcherTimer(DispatcherPriority.Input, host.Dispatcher) { Interval = TimeSpan.FromMilliseconds(50) };
        timer.Tick += (_, _) => Update();
    }

    public void Start()
    {
        host.StateChanged += OnHostChanged;
        host.IsVisibleChanged += OnHostVisibleChanged;
        Update();
    }

    public void Dispose()
    {
        timer.Stop();
        host.StateChanged -= OnHostChanged;
        host.IsVisibleChanged -= OnHostVisibleChanged;
    }

    private void OnHostChanged(object? sender, EventArgs e) => Update();

    private void OnHostVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => Update();

    private void Update()
    {
        // The call fails on the secure desktop (lock screen, UAC). Try again on the next tick.
        if (!PInvoke.GetCursorPos(out System.Drawing.Point point)) return;
        var cursor = new PixelPoint(point.X, point.Y);
        PixelRect bar = chrome.BarBounds;
        bool wasVisible = state.IsVisible;
        state = HoverVisibilityModel.Evaluate(state, new HoverInput(time.GetElapsedTime(startedAt), cursor,
            sync.HostBounds, bar, sync.Scale, HasKeyboardNavigationFocus: false, sync.IsHostShown));
        if (state.IsVisible != wasVisible) chrome.ShowBar(state.IsVisible);

        // Only the bar itself may take clicks. The shadow and ring stay click-through even while it is visible.
        bool overBar = cursor.X >= bar.X && cursor.X < bar.X + bar.Width
            && cursor.Y >= bar.Y && cursor.Y < bar.Y + bar.Height;
        sync.SetClickThrough(state.IsClickThrough || !overBar);
        timer.IsEnabled = state.IsPollingEnabled;
    }
}
