using System.ComponentModel;
using System.Windows;
using iMirror.App.Views;

namespace iMirror.App.Services;

/// <summary>Decides when the phone is on screen. Closing only hides it; <see cref="Quit"/> ends the app.</summary>
public sealed class WindowLifetime(HostWindow host, ChromeWindow chrome, ChromeSync sync) : IDisposable
{
    private bool isQuitting;

    /// <summary>Raised while both windows still exist, so the video can leave the host first.</summary>
    public event Action? Quitting;

    /// <summary>Raised when the user closed the window and the app keeps running.</summary>
    public event Action? HiddenByUser;

    public bool IsShown => sync.IsHostShown;

    public void Start() => host.Closing += OnClosing;

    public void Dispose() => host.Closing -= OnClosing;

    /// <summary>Brings the phone to the front and makes it the active window.</summary>
    public void Show()
    {
        Reveal(activate: true);
        host.Activate();
    }

    /// <summary>Puts the phone on top without taking the keyboard from the app the user is typing in.</summary>
    public void ShowQuietly()
    {
        if (host.IsVisible) return;
        Reveal(activate: false);
        // A window shown without activation keeps its old place, possibly behind others. Passing through the
        // topmost level lifts it above them.
        bool pinned = host.Topmost;
        host.Topmost = chrome.Topmost = true;
        host.Topmost = chrome.Topmost = pinned;
    }

    public void Hide()
    {
        chrome.Hide();
        host.Hide();
    }

    public void Quit()
    {
        if (isQuitting) return;
        isQuitting = true;
        Quitting?.Invoke();
        Application.Current.Shutdown();
    }

    private void Reveal(bool activate)
    {
        host.ShowActivated = activate;
        host.Show();
        if (activate && host.WindowState == WindowState.Minimized) host.WindowState = WindowState.Normal;
        chrome.Show();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (isQuitting) return;
        e.Cancel = true;
        // WPF does not allow hiding a window from inside its own Closing event.
        host.Dispatcher.InvokeAsync(() =>
        {
            Hide();
            HiddenByUser?.Invoke();
        });
    }
}
