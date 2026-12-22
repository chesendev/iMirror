using System.Windows.Threading;
using iMirror.Core.State;

namespace iMirror.App.Services;

/// <summary>Follows the phone connection and takes care of its video window. Runs on the UI thread.</summary>
public sealed class VideoPresenter(
    UxPlayProcessService engine, VideoWindowLocator locator, Dispatcher dispatcher) : IDisposable
{
    private CancellationTokenSource? search;

    public void Start() => engine.StatusChanged += OnStatusChanged;

    public void Dispose()
    {
        engine.StatusChanged -= OnStatusChanged;
        StopSearch();
    }

    private void OnStatusChanged(EngineStatus status) => dispatcher.InvokeAsync(() => FollowAsync(status));

    private async Task FollowAsync(EngineStatus status)
    {
        if (status.State != MirrorState.Connected)
        {
            StopSearch();
            return;
        }

        if (search is not null) return;
        search = new CancellationTokenSource();
        CancellationToken token = search.Token;
        try
        {
            if (await locator.FindAsync(status.ProcessId, token) == 0)
                engine.ReportWindow(status.Session, Signal.EmbedTimeout);
        }
        catch (OperationCanceledException)
        {
            // The phone left first.
        }
    }

    private void StopSearch()
    {
        search?.Cancel();
        search?.Dispose();
        search = null;
    }
}
