using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace iMirror.App.Native;

/// <summary>
/// Reports window events of one process. Create and dispose it on a thread with a message loop, because
/// out-of-context events are delivered there.
/// </summary>
internal sealed class WinEventHook : IDisposable
{
    // Windows keeps only a raw function pointer. Without this field the GC could free the delegate.
    private readonly WINEVENTPROC callback;
    private readonly UnhookWinEventSafeHandle handle;

    public WinEventHook(uint processId, uint firstEvent, uint lastEvent, Action<uint, HWND> onWindowEvent)
    {
        callback = (_, kind, hwnd, objectId, childId, _, _) =>
        {
            if (hwnd != default && objectId == (int)OBJECT_IDENTIFIER.OBJID_WINDOW && childId == 0)
                onWindowEvent(kind, hwnd);
        };
        handle = PInvoke.SetWinEventHook(firstEvent, lastEvent, null, callback, processId, 0, 0);
        if (handle.IsInvalid) throw new InvalidOperationException("SetWinEventHook failed.");
    }

    public void Dispose()
    {
        handle.Dispose();
        GC.KeepAlive(callback);
    }
}
