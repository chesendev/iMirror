using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using H.NotifyIcon;
using iMirror.App.ViewModels;

namespace iMirror.App.Services;

/// <summary>The tray icon is the only way back to a hidden phone, and the only way to quit.</summary>
public sealed class TrayIconService(WindowLifetime windows, MainViewModel viewModel, SettingsStore settings, ScreenshotService screenshots) : IDisposable
{
    private TaskbarIcon? icon;

    public void Start()
    {
        var toggle = new MenuItem();
        toggle.Click += (_, _) => Toggle();
        MenuItem pin = Switch("Always on top", viewModel.TogglePinCommand, nameof(MainViewModel.IsPinned));
        MenuItem mute = Switch("Mute", viewModel.ToggleMuteCommand, nameof(MainViewModel.IsMuted));
        var folder = new MenuItem { Header = "Open screenshots folder" };
        folder.Click += (_, _) => OpenScreenshots();
        var quit = new MenuItem { Header = "Quit" };
        quit.Click += (_, _) => windows.Quit();

        var menu = new ContextMenu { Items = { toggle, pin, mute, new Separator(), folder, new Separator(), quit } };
        menu.Opened += (_, _) => toggle.Header = windows.IsShown ? "Hide" : "Show";

        icon = new TaskbarIcon
        {
            IconSource = new BitmapImage(new Uri("pack://application:,,,/Assets/iMirror.ico")),
            ToolTipText = "iMirror",
            ContextMenu = menu,
            NoLeftClickDelay = true
        };
        icon.TrayLeftMouseUp += (_, _) => windows.Show();
        // Efficiency mode would throttle the whole process, including the video window handling.
        icon.ForceCreate(enablesEfficiencyMode: false);
        windows.HiddenByUser += ExplainOnce;
        screenshots.Finished += OnScreenshot;
    }

    public void Dispose()
    {
        windows.HiddenByUser -= ExplainOnce;
        screenshots.Finished -= OnScreenshot;
        icon?.Dispose();
    }

    private MenuItem Switch(string header, ICommand command, string property)
    {
        var item = new MenuItem { Header = header, Command = command };
        item.SetBinding(MenuItem.IsCheckedProperty, new Binding(property) { Source = viewModel, Mode = BindingMode.OneWay });
        return item;
    }

    private void Toggle()
    {
        if (windows.IsShown) windows.Hide();
        else windows.Show();
    }

    private static void OpenScreenshots()
    {
        Directory.CreateDirectory(AppPaths.Pictures);
        Process.Start(new ProcessStartInfo(AppPaths.Pictures) { UseShellExecute = true })?.Dispose();
    }

    private void OnScreenshot(string? file)
    {
        if (file is null) icon?.ShowNotification("Screenshot failed", "The iPhone screen could not be read. Try again.");
        else icon?.ShowNotification("Screenshot saved", Path.GetFileName(file));
    }

    private void ExplainOnce()
    {
        if (settings.Current.IsTrayHintShown) return;
        settings.Update(s => s with { IsTrayHintShown = true });
        icon?.ShowNotification("iMirror is still running", "Connect your iPhone any time. To quit, right-click this icon.");
    }
}
