using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.Storage.Xps;

namespace iMirror.App.Native;

internal static class WindowCapture
{
    // PW_RENDERFULLCONTENT: without it a Direct3D window comes out black.
    private const PRINT_WINDOW_FLAGS RenderFullContent = (PRINT_WINDOW_FLAGS)2;

    /// <summary>Copies a window's own pixels, or returns null when there is nothing but black.</summary>
    public static BitmapSource? Copy(HWND window)
    {
        if (!PInvoke.GetClientRect(window, out RECT size) || size.right <= 0 || size.bottom <= 0) return null;
        HDC screen = PInvoke.GetDC(default);
        HDC memory = PInvoke.CreateCompatibleDC(screen);
        HBITMAP bitmap = PInvoke.CreateCompatibleBitmap(screen, size.right, size.bottom);
        HGDIOBJ previous = PInvoke.SelectObject(memory, bitmap);
        try
        {
            if (!PInvoke.PrintWindow(window, memory, RenderFullContent)) return null;
            PInvoke.SelectObject(memory, previous);
            BitmapSource copy = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            // Drops the alpha channel, which GDI leaves undefined.
            var opaque = new FormatConvertedBitmap(copy, PixelFormats.Bgr24, null, 0);
            opaque.Freeze();
            return IsBlack(opaque) ? null : opaque;
        }
        finally
        {
            PInvoke.SelectObject(memory, previous);
            PInvoke.DeleteObject(bitmap);
            PInvoke.DeleteDC(memory);
            _ = PInvoke.ReleaseDC(default, screen);
        }
    }

    private static bool IsBlack(BitmapSource image)
    {
        int stride = (image.PixelWidth * 3) + 3 & ~3;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        return !pixels.AsSpan().ContainsAnyExcept((byte)0);
    }
}
