using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;

namespace iMirror.App.Native;

internal static class DwmHelper
{
    /// <summary>The window region already shapes the phone. A second, system rounding would show at the corners.</summary>
    public static unsafe void DisableCornerRounding(HWND window)
    {
        var preference = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_DONOTROUND;
        PInvoke.DwmSetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE,
            &preference, sizeof(DWM_WINDOW_CORNER_PREFERENCE)).ThrowOnFailure();
    }
}
