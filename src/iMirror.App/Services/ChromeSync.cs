using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using iMirror.App.Native;
using iMirror.App.ViewModels;
using iMirror.App.Views;
using iMirror.Core.Layout;
using iMirror.Core.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace iMirror.App.Services;

/// <summary>
/// Shapes HostWindow like a phone and keeps ChromeWindow exactly on top of it. The host is the only window
/// that is ever moved directly; the overlay follows from its position messages (§9.6).
/// </summary>
public sealed class ChromeSync(HostWindow host, ChromeWindow chrome, MainViewModel viewModel, SettingsStore settings) : IDisposable
{
    // Portrait size the engine reports by default (F0.3). It shapes the idle phone before any video arrives.
    private static readonly VideoSize IdleSize = new(498, 1080);

    private VideoSize video = IdleSize;
    private HWND hostHandle;
    private HWND chromeHandle;
    private HwndSource? source;
    private bool relayoutOnRestore;
    private bool isPlaced;
    private (int Width, int Height) shaped;
    private (int Width, int Height) filled;
    private (int Width, int Height, double Scale) drawn;

    /// <summary>Raised when the host's size changes, so its video child can follow.</summary>
    public event Action? HostResized;

    public nint HostHandle => hostHandle;

    /// <summary>What the phone sends, not the size on screen.</summary>
    public VideoSize VideoSize => video;

    public PixelRect HostBounds
    {
        get
        {
            if (!PInvoke.GetWindowRect(hostHandle, out RECT r)) throw LastError();
            return new(r.left, r.top, r.right - r.left, r.bottom - r.top);
        }
    }

    public double Scale => VisualTreeHelper.GetDpi(host).DpiScaleX;

    public bool IsHostShown => host.IsVisible && !PInvoke.IsIconic(hostHandle);

    public void Show()
    {
        hostHandle = new(new WindowInteropHelper(host).EnsureHandle());
        source = HwndSource.FromHwnd(hostHandle);
        source.AddHook(OnHostMessage);
        DwmHelper.DisableCornerRounding(hostHandle);
        PixelRect start = StartBounds();
        Move(hostHandle, start);
        host.Topmost = viewModel.IsPinned;
        chrome.Topmost = viewModel.IsPinned;

        host.Show();
        chrome.Owner = host;
        chromeHandle = new(new WindowInteropHelper(chrome).EnsureHandle());
        SetChromeStyle(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE
            | WINDOW_EX_STYLE.WS_EX_TRANSPARENT, on: true);
        Sync();
        chrome.Show();
        // Showing on a monitor with another scale makes WPF resize the window.
        if (HostBounds != start) Move(hostHandle, start);
        isPlaced = true;
        Sync();

        // Each window gets its own DPI message, and WPF resizes it. Line them up again once both are done.
        host.DpiChanged += OnDpiChanged;
        chrome.DpiChanged += OnDpiChanged;
        chrome.DragStarted += Drag;
        viewModel.MinimizeRequested += Minimize;
        viewModel.CloseRequested += host.Close;
        viewModel.PropertyChanged += OnViewModelChanged;
    }

    /// <summary>Turns the phone to the video's orientation. Null brings back the idle portrait shape.</summary>
    public void SetVideoSize(VideoSize? size)
    {
        VideoSize next = size ?? IdleSize;
        if (next == video) return;
        video = next;
        RelayoutWhenShown();
    }

    public void SetClickThrough(bool on) => SetChromeStyle(WINDOW_EX_STYLE.WS_EX_TRANSPARENT, on);

    public void Dispose()
    {
        host.DpiChanged -= OnDpiChanged;
        chrome.DpiChanged -= OnDpiChanged;
        chrome.DragStarted -= Drag;
        viewModel.MinimizeRequested -= Minimize;
        viewModel.CloseRequested -= host.Close;
        viewModel.PropertyChanged -= OnViewModelChanged;
        source?.RemoveHook(OnHostMessage);
    }

    private static Win32Exception LastError() => new(Marshal.GetLastPInvokeError());

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.Size):
                RelayoutWhenShown();
                break;
            case nameof(MainViewModel.IsPinned):
                // Both windows, or the frame and the video could end up on different levels (§9.8).
                host.Topmost = viewModel.IsPinned;
                chrome.Topmost = viewModel.IsPinned;
                // Clicking the overlay never activates us, so the app behind is still the active one. Windows does
                // not raise an already active window on a click, which would leave us stuck on top of it.
                if (!viewModel.IsPinned) host.Activate();
                break;
        }
    }

    private void RelayoutWhenShown()
    {
        // A minimized window has no useful position. Restoring it lays it out.
        if (PInvoke.IsIconic(hostHandle)) relayoutOnRestore = true;
        else Relayout();
    }

    private void Relayout() => Move(hostHandle,
        LayoutCalculator.CalculateAround(viewModel.Size, video, Monitors.Of(hostHandle).WorkArea, Scale, HostBounds).Host);

    /// <summary>Where the window was last time, or the middle of the main screen.</summary>
    private PixelRect StartBounds()
    {
        AppSettings known = settings.Current;
        IReadOnlyList<MonitorDescription> monitors = Monitors.All();
        MonitorDescription monitor = monitors.FirstOrDefault(m => m.Name == known.LastMonitor)
            ?? monitors.FirstOrDefault(m => m.IsPrimary)
            ?? Monitors.Of(hostHandle);
        return known.Centers.TryGetValue(monitor.Name, out PixelPoint center)
            ? LayoutCalculator.CalculateAround(viewModel.Size, video, monitor.WorkArea, monitor.Scale,
                new(center.X, center.Y, 0, 0)).Host
            : LayoutCalculator.Calculate(viewModel.Size, video, monitor.WorkArea, monitor.Scale).Host;
    }

    private void RememberPosition(PixelRect bounds)
    {
        var center = new PixelPoint(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        string monitor = Monitors.Of(hostHandle).Name;
        settings.Update(s => s.WithPosition(monitor, center));
    }

    private nint OnHostMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == PInvoke.WM_WINDOWPOSCHANGED) Sync();
        return 0;
    }

    private void OnDpiChanged(object sender, DpiChangedEventArgs e) => host.Dispatcher.InvokeAsync(Sync);

    private void Sync()
    {
        // A minimized window reports a fake position far off screen.
        if (PInvoke.IsIconic(hostHandle)) return;
        if (relayoutOnRestore)
        {
            relayoutOnRestore = false;
            host.Dispatcher.InvokeAsync(Relayout);
        }

        double scale = Scale;
        WindowLayout layout = LayoutCalculator.ForHost(HostBounds, scale);
        var size = (layout.Host.Width, layout.Host.Height);
        Shape(layout);
        if (size != filled)
        {
            filled = size;
            HostResized?.Invoke();
        }

        if (isPlaced) RememberPosition(layout.Host);
        if (chromeHandle == default) return;

        Move(chromeHandle, layout.Chrome);
        if (drawn == (size.Width, size.Height, scale)) return;
        drawn = (size.Width, size.Height, scale);
        chrome.ApplyLayout(layout, scale);
    }

    private void Shape(WindowLayout layout)
    {
        var size = (layout.Host.Width, layout.Host.Height);
        if (size == shaped) return;
        shaped = size; // Set first: SetWindowRgn sends position messages that lead back here.

        // Right and bottom are exclusive, and the ellipse size is a diameter.
        HRGN region = PInvoke.CreateRoundRectRgn(0, 0, size.Width + 1, size.Height + 1, 2 * layout.Radius, 2 * layout.Radius);
        if (region.IsNull) throw new InvalidOperationException("CreateRoundRectRgn failed.");
        if (PInvoke.SetWindowRgn(hostHandle, region, true) == 0)
        {
            PInvoke.DeleteObject(region); // Still ours only because the call failed.
            throw new InvalidOperationException("SetWindowRgn failed.");
        }
    }

    private static void Move(HWND window, PixelRect to)
    {
        if (!PInvoke.SetWindowPos(window, default, to.X, to.Y, to.Width, to.Height,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER))
        {
            throw LastError();
        }
    }

    private void SetChromeStyle(WINDOW_EX_STYLE flags, bool on)
    {
        var current = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(chromeHandle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        WINDOW_EX_STYLE wanted = on ? current | flags : current & ~flags;
        if (wanted == current) return;
        if (PInvoke.SetWindowLong(chromeHandle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)wanted) == 0) throw LastError();
    }

    private void Minimize() => host.WindowState = WindowState.Minimized;

    /// <summary>Hands the drag to Windows, which runs its normal move loop on the host.</summary>
    private void Drag()
    {
        PInvoke.ReleaseCapture();
        PInvoke.SendMessage(hostHandle, PInvoke.WM_NCLBUTTONDOWN, PInvoke.HTCAPTION, 0);
    }
}
