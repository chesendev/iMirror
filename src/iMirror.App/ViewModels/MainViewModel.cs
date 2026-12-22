using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using iMirror.App.Services;
using iMirror.Core.Layout;
using iMirror.Core.State;

namespace iMirror.App.ViewModels;

/// <summary>Turns engine status into text and actions for both windows.</summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly UxPlayProcessService engine;
    private readonly Dispatcher dispatcher;

    private readonly SettingsStore settings;

    public MainViewModel(UxPlayProcessService engine, SettingsStore settings, Dispatcher dispatcher)
    {
        this.engine = engine;
        this.settings = settings;
        Size = settings.Current.Size;
        IsPinned = settings.Current.IsPinned;
        IsMuted = settings.Current.IsMuted;
        this.dispatcher = dispatcher;
        engine.StatusChanged += OnStatusChanged;
        Show(engine.Status);
    }

    public event Action? MinimizeRequested;

    public event Action? CloseRequested;

    public event Action? ScreenshotRequested;

    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    public partial string Detail { get; private set; } = "";

    /// <summary>One or two words for the narrow hover bar.</summary>
    [ObservableProperty]
    public partial string ShortStatus { get; private set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RetryCommand))]
    public partial bool CanRetry { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TakeScreenshotCommand))]
    public partial bool HasVideo { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeHint))]
    public partial SizePreset Size { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PinHint))]
    public partial bool IsPinned { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MuteHint))]
    public partial bool IsMuted { get; private set; }

    public string SizeHint => $"Size: {Size} (click for {Next(Size)})";

    public string PinHint => IsPinned ? "Always on top: on" : "Always on top: off";

    public string MuteHint => IsMuted ? "iPhone sound: muted" : "iPhone sound: on";

    public void Dispose() => engine.StatusChanged -= OnStatusChanged;

    [RelayCommand(CanExecute = nameof(CanRetry))]
    private void Retry() => engine.RequestRetry();

    [RelayCommand]
    private void CycleSize()
    {
        Size = Next(Size);
        settings.Update(s => s with { Size = Size });
    }

    [RelayCommand]
    private void TogglePin()
    {
        IsPinned = !IsPinned;
        settings.Update(s => s with { IsPinned = IsPinned });
    }

    [RelayCommand]
    private void ToggleMute()
    {
        IsMuted = !IsMuted;
        settings.Update(s => s with { IsMuted = IsMuted });
    }

    [RelayCommand(CanExecute = nameof(HasVideo))]
    private void TakeScreenshot() => ScreenshotRequested?.Invoke();

    private static SizePreset Next(SizePreset size) => size switch
    {
        SizePreset.Small => SizePreset.Medium,
        SizePreset.Medium => SizePreset.Large,
        _ => SizePreset.Small
    };

    [RelayCommand]
    private void Minimize() => MinimizeRequested?.Invoke();

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke();

    private void OnStatusChanged(EngineStatus status) => dispatcher.InvokeAsync(() => Show(status));

    private void Show(EngineStatus status)
    {
        (Title, Detail, ShortStatus) = status.State switch
        {
            MirrorState.EngineMissing => ("Engine not found",
                $"{status.Problem} Build it with scripts/build-engine.sh, then try again.", "No engine"),
            MirrorState.Starting => ("Starting…", status.Problem ?? "Getting the receiver ready.", "Starting"),
            MirrorState.Advertising when status.Problem is not null => ("Video is in another window", status.Problem, "Connected"),
            MirrorState.Advertising => ("Ready to connect",
                "On your iPhone, open Control Center → Screen Mirroring → iMirror", "Ready"),
            MirrorState.Connected or MirrorState.Streaming => ("iPhone connected", "Opening the video…", "Connected"),
            MirrorState.Recovering => ("Restarting…", status.Problem ?? "The receiver is restarting.", "Restarting"),
            MirrorState.Error => ("Something went wrong", status.Problem ?? "The receiver keeps stopping.", "Error"),
            _ => ("Stopped", "", "Stopped")
        };
        HasVideo = status.State == MirrorState.Streaming;
        CanRetry = status.State is MirrorState.EngineMissing or MirrorState.Error;
    }
}
