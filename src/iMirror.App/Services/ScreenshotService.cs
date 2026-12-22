using System.IO;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using iMirror.App.Native;
using iMirror.App.ViewModels;
using iMirror.App.Views;
using iMirror.Core.Layout;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace iMirror.App.Services;

/// <summary>
/// Saves the phone's screen at the size the phone sends. The embedded window can only be read as large as it is
/// on screen, so it visits an off-screen window of the full size for a moment. A white flash covers the gap.
/// </summary>
public sealed class ScreenshotService(
    MainViewModel viewModel, WindowEmbedder embedder, ChromeSync sync, ChromeWindow chrome, TimeProvider time,
    ILogger<ScreenshotService> logger) : IDisposable
{
    // Long enough for the engine to draw several frames at the new size.
    private static readonly TimeSpan RedrawTime = TimeSpan.FromMilliseconds(80);

    private bool isBusy;

    /// <summary>Raised on the UI thread with the saved file, or null when it failed.</summary>
    public event Action<string?>? Finished;

    public void Start() => viewModel.ScreenshotRequested += OnRequested;

    public void Dispose() => viewModel.ScreenshotRequested -= OnRequested;

    private async void OnRequested()
    {
        if (isBusy) return;
        isBusy = true;
        try
        {
            string? file = await TakeAsync(CancellationToken.None);
            if (file is null) logger.LogWarning("Screenshot failed, the video could not be read");
            Finished?.Invoke(file);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Screenshot failed");
            Finished?.Invoke(null);
        }
        finally
        {
            isBusy = false;
        }
    }

    private async Task<string?> TakeAsync(CancellationToken cancellationToken)
    {
        BitmapSource? image;
        await chrome.ShowFlashAsync();
        try
        {
            image = await CopyAtFullSizeAsync(sync.VideoSize, cancellationToken) ?? embedder.Copy();
        }
        finally
        {
            chrome.HideFlash();
        }

        if (image is null) return null;
        DateTimeOffset now = time.GetLocalNow();
        string file = await Task.Run(() => Save(image, now), cancellationToken);
        logger.LogInformation("Screenshot saved, {Width}x{Height}", image.PixelWidth, image.PixelHeight);
        return file;
    }

    private async Task<BitmapSource?> CopyAtFullSizeAsync(VideoSize size, CancellationToken cancellationToken)
    {
        // Left of every monitor. It has to be visible, because hidden windows are not drawn.
        int left = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_XVIRTUALSCREEN) - size.Width - 100;
        using var stage = new HwndSource(new HwndSourceParameters("iMirror screenshot")
        {
            WindowStyle = unchecked((int)(WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_VISIBLE | WINDOW_STYLE.WS_CLIPCHILDREN)),
            ExtendedWindowStyle = (int)(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE)
        });
        var stageWindow = new HWND(stage.Handle);
        PInvoke.SetWindowPos(stageWindow, default, left, 0, size.Width, size.Height,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER);
        if (!embedder.TryMoveTo(stageWindow)) return null;
        try
        {
            await Task.Delay(RedrawTime, time, cancellationToken);
            return embedder.Copy();
        }
        finally
        {
            // Before the stage is destroyed, because that would destroy the video window with it.
            embedder.MoveBack(stageWindow);
        }
    }

    private static string Save(BitmapSource image, DateTimeOffset now)
    {
        Directory.CreateDirectory(AppPaths.Pictures);
        string name = Path.Combine(AppPaths.Pictures, $"iMirror_{now:yyyyMMdd_HHmmss}");
        string file = name + ".png";
        for (int n = 2; File.Exists(file); n++) file = $"{name}_{n}.png";

        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        using FileStream stream = File.Create(file);
        encoder.Save(stream);
        return file;
    }
}
