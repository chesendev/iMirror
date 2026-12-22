using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace iMirror.App.Native;

internal static class WindowProbe
{
    /// <summary>
    /// Asks before touching a window of another process. Most window calls wait for its thread, so a hung engine
    /// would hang us too (§10.7).
    /// </summary>
    public static unsafe bool IsResponding(HWND window) => PInvoke.SendMessageTimeout(window, PInvoke.WM_NULL, 0, 0,
        SEND_MESSAGE_TIMEOUT_FLAGS.SMTO_ABORTIFHUNG, 500, null) != 0;
}
