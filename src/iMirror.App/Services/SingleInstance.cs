using Windows.Win32;

namespace iMirror.App.Services;

/// <summary>
/// One iMirror per user session. A second one could not share the engine's ports, so it asks the first to
/// show itself and exits.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string EventName = @"Local\iMirror.Show";
    // ASFW_ANY
    private const uint AnyProcess = uint.MaxValue;

    private readonly EventWaitHandle signal;
    private RegisteredWaitHandle? registration;

    private SingleInstance(EventWaitHandle signal) => this.signal = signal;

    /// <summary>Returns null when another instance is running. That one has been asked to show itself.</summary>
    public static SingleInstance? TryAcquire()
    {
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, EventName, out bool isFirst);
        if (isFirst) return new SingleInstance(signal);

        // The user just started this process, so it may come to the front. Pass that right on.
        PInvoke.AllowSetForegroundWindow(AnyProcess);
        signal.Set();
        signal.Dispose();
        return null;
    }

    /// <summary>The callback runs on a pool thread.</summary>
    public void OnShowRequested(Action callback) => registration = ThreadPool.RegisterWaitForSingleObject(
        signal, (_, _) => callback(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        registration?.Unregister(null);
        signal.Dispose();
    }
}
