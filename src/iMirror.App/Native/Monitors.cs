using System.Runtime.InteropServices;
using iMirror.Core.Layout;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace iMirror.App.Native;

/// <param name="WorkArea">Screen area without the taskbar, in physical pixels.</param>
internal sealed record MonitorDescription(string Name, bool IsPrimary, PixelRect WorkArea, double Scale);

internal static class Monitors
{
    // MONITORINFOF_PRIMARY
    private const uint PrimaryFlag = 1;

    public static MonitorDescription Of(HWND window) =>
        Describe(PInvoke.MonitorFromWindow(window, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));

    public static unsafe IReadOnlyList<MonitorDescription> All()
    {
        var monitors = new List<MonitorDescription>();
        MONITORENUMPROC visit = (monitor, _, _, _) =>
        {
            monitors.Add(Describe(monitor));
            return true;
        };
        PInvoke.EnumDisplayMonitors(default, null, visit, 0);
        GC.KeepAlive(visit);
        return monitors;
    }

    private static unsafe MonitorDescription Describe(HMONITOR monitor)
    {
        var info = new MONITORINFOEXW();
        info.monitorInfo.cbSize = (uint)Marshal.SizeOf<MONITORINFOEXW>();
        if (!PInvoke.GetMonitorInfo(monitor, (MONITORINFO*)&info))
            throw new InvalidOperationException("The monitor work area is not available.");

        // Always true on Windows 11. It tells the compiler that the per-monitor DPI call exists.
        if (!OperatingSystem.IsWindowsVersionAtLeast(10)) throw new PlatformNotSupportedException();
        PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint dpi, out _).ThrowOnFailure();
        RECT area = info.monitorInfo.rcWork;
        return new(info.szDevice.ToString(), (info.monitorInfo.dwFlags & PrimaryFlag) != 0,
            new(area.left, area.top, area.right - area.left, area.bottom - area.top), dpi / 96.0);
    }
}
