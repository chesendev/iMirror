using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using iMirror.App.Native;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace iMirror.App.Services;

/// <summary>
/// Makes the engine's video window a child of our host window. It never sends WM_CLOSE to it, because closing
/// that window ends the phone's stream (F0.2).
/// </summary>
public sealed class WindowEmbedder(ILogger<WindowEmbedder> logger)
{
    private const WINDOW_STYLE TopLevelStyles = WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_CAPTION | WINDOW_STYLE.WS_THICKFRAME
        | WINDOW_STYLE.WS_SYSMENU | WINDOW_STYLE.WS_MINIMIZEBOX | WINDOW_STYLE.WS_MAXIMIZEBOX;

    private const WINDOW_EX_STYLE TopLevelExStyles = WINDOW_EX_STYLE.WS_EX_DLGMODALFRAME | WINDOW_EX_STYLE.WS_EX_WINDOWEDGE
        | WINDOW_EX_STYLE.WS_EX_CLIENTEDGE | WINDOW_EX_STYLE.WS_EX_STATICEDGE | WINDOW_EX_STYLE.WS_EX_APPWINDOW;

    private HWND video;
    private HWND host;
    private HWND stage;
    private WINDOW_STYLE originalStyle;
    private WINDOW_EX_STYLE originalExStyle;

    public bool TryEmbed(nint videoWindow, nint hostWindow)
    {
        var window = new HWND(videoWindow);
        if (!WindowProbe.IsResponding(window)) return false;

        video = window;
        host = new HWND(hostWindow);
        // Hide first, so the user never sees the window lose its frame or jump.
        PInvoke.ShowWindow(video, SHOW_WINDOW_CMD.SW_HIDE);
        originalStyle = (WINDOW_STYLE)(uint)PInvoke.GetWindowLong(video, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        originalExStyle = (WINDOW_EX_STYLE)(uint)PInvoke.GetWindowLong(video, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        try
        {
            SetLong(WINDOW_LONG_PTR_INDEX.GWL_STYLE, (uint)((originalStyle & ~TopLevelStyles) | WINDOW_STYLE.WS_CHILD));
            SetLong(WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (uint)(originalExStyle & ~TopLevelExStyles));
            if (PInvoke.SetParent(video, host).IsNull) throw LastError();
            Fill(SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
            PInvoke.ShowWindow(video, SHOW_WINDOW_CMD.SW_SHOWNA);
            return true;
        }
        catch (Win32Exception exception)
        {
            logger.LogError(exception, "Video window could not be embedded");
            Release(show: true);
            return false;
        }
    }

    /// <summary>Resizes the video after the host. Asynchronous, so a busy engine cannot stall a window drag.</summary>
    public void Fill()
    {
        if (video.IsNull || !stage.IsNull || !PInvoke.IsWindow(video)) return;
        try
        {
            Fill(SET_WINDOW_POS_FLAGS.SWP_ASYNCWINDOWPOS);
        }
        catch (Win32Exception exception)
        {
            logger.LogWarning(exception, "Video window could not be resized");
        }
    }

    /// <summary>Reads the video where it currently is. Null when there is no video or it cannot be read.</summary>
    public BitmapSource? Copy() =>
        !video.IsNull && WindowProbe.IsResponding(video) ? WindowCapture.Copy(video) : null;

    /// <summary>Lends the video to another window of ours, filling it. The host keeps its shape meanwhile.</summary>
    internal bool TryMoveTo(HWND target)
    {
        if (video.IsNull || !stage.IsNull || !WindowProbe.IsResponding(video)) return false;
        if (PInvoke.SetParent(video, target).IsNull) return false;
        stage = target;
        FillParent(target);
        return true;
    }

    /// <summary>Ends <see cref="TryMoveTo"/>. The phone may have left or reconnected in between.</summary>
    internal void MoveBack(HWND from)
    {
        if (stage != from) return;
        stage = default;
        if (video.IsNull || !PInvoke.IsWindow(video)) return;
        if (PInvoke.SetParent(video, host).IsNull) logger.LogWarning("Video window could not be moved back");
        FillParent(host);
    }

    /// <summary>
    /// Gives the window back to the engine, hidden. Returns false when the engine does not respond; it must then
    /// be killed, because our host cannot be destroyed safely while it still has that child.
    /// </summary>
    public bool TryDetach()
    {
        if (video.IsNull) return true;
        if (PInvoke.IsWindow(video) && !WindowProbe.IsResponding(video) && PInvoke.IsWindow(video)) return false;
        Release(show: false);
        return true;
    }

    /// <summary>Forgets a window whose process is gone.</summary>
    public void Forget() => video = stage = default;

    private void Release(bool show)
    {
        try
        {
            if (!PInvoke.IsWindow(video)) return;
            PInvoke.ShowWindow(video, SHOW_WINDOW_CMD.SW_HIDE);
            PInvoke.SetParent(video, default);
            SetLong(WINDOW_LONG_PTR_INDEX.GWL_STYLE, (uint)(originalStyle & ~WINDOW_STYLE.WS_VISIBLE));
            SetLong(WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (uint)originalExStyle);
            if (show) PInvoke.ShowWindow(video, SHOW_WINDOW_CMD.SW_SHOWNA);
        }
        catch (Win32Exception exception)
        {
            // The engine destroys this window itself when the phone leaves, possibly between two of our calls.
            logger.LogDebug(exception, "Video window vanished while detaching");
        }
        finally
        {
            video = stage = default;
        }
    }

    private void FillParent(HWND parent)
    {
        if (!PInvoke.GetClientRect(parent, out RECT client) || !PInvoke.SetWindowPos(video, default, 0, 0, client.right, client.bottom,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_ASYNCWINDOWPOS))
        {
            logger.LogWarning("Video window could not be resized, error {ErrorCode}", Marshal.GetLastPInvokeError());
        }
    }

    private void Fill(SET_WINDOW_POS_FLAGS extra)
    {
        if (!PInvoke.GetClientRect(host, out RECT client)) throw LastError();
        if (!PInvoke.SetWindowPos(video, default, 0, 0, client.right, client.bottom,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | extra))
        {
            throw LastError();
        }
    }

    private void SetLong(WINDOW_LONG_PTR_INDEX index, uint value)
    {
        // Zero is also a valid previous value, so only the error code tells a failure apart.
        if (PInvoke.SetWindowLong(video, index, unchecked((int)value)) == 0 && Marshal.GetLastPInvokeError() != 0)
            throw LastError();
    }

    private static Win32Exception LastError() => new(Marshal.GetLastPInvokeError());
}
