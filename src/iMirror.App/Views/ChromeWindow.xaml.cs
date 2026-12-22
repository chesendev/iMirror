using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using iMirror.App.ViewModels;
using iMirror.Core.Layout;

namespace iMirror.App.Views;

public partial class ChromeWindow : Window
{
    // The ring straddles the jagged region edge: this much outside it, the rest inside (§9.4).
    private const double RingOutside = 1.5;
    // Below this width the buttons need the room that the status text would take.
    private const double CompactWidth = 240;

    private static readonly DependencyPropertyKey IsCompactKey = DependencyProperty.RegisterReadOnly(
        nameof(IsCompact), typeof(bool), typeof(ChromeWindow), new PropertyMetadata(false));

    private static readonly Duration FadeTime = new(TimeSpan.FromMilliseconds(150));

    public ChromeWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        DragArea.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            DragStarted?.Invoke();
        };
    }

    public event Action? DragStarted;

    /// <summary>True on a narrow phone, where the bar keeps only what fits next to a usable drag area.</summary>
    public bool IsCompact => (bool)GetValue(IsCompactKey.DependencyProperty);

    /// <summary>Hover bar bounds in physical screen pixels, matching GetCursorPos.</summary>
    public PixelRect BarBounds
    {
        get
        {
            if (PresentationSource.FromVisual(Bar) is null) return default;
            Point start = Bar.PointToScreen(default);
            Point end = Bar.PointToScreen(new Point(Bar.ActualWidth, Bar.ActualHeight));
            return new((int)start.X, (int)start.Y, (int)(end.X - start.X), (int)(end.Y - start.Y));
        }
    }

    public void ApplyLayout(WindowLayout layout, double scale)
    {
        double margin = DpiMath.Dips(layout.Host.X - layout.Chrome.X, scale);
        double radius = DpiMath.Dips(layout.Radius, scale);
        double width = DpiMath.Dips(layout.Host.Width, scale);
        double height = DpiMath.Dips(layout.Host.Height, scale);

        SetValue(IsCompactKey, width < CompactWidth);
        StatusText.Visibility = IsCompact ? Visibility.Collapsed : Visibility.Visible;

        Shadow.Margin = new Thickness(margin);
        Shadow.CornerRadius = new CornerRadius(radius);
        var everything = new RectangleGeometry(new Rect(0, 0, width + 2 * margin, height + 2 * margin));
        var video = new RectangleGeometry(new Rect(margin, margin, width, height), radius, radius);
        var clip = new CombinedGeometry(GeometryCombineMode.Exclude, everything, video);
        clip.Freeze();
        ShadowLayer.Clip = clip;

        Flash.Margin = new Thickness(margin);
        Flash.CornerRadius = new CornerRadius(radius);

        Ring.Margin = new Thickness(margin - RingOutside);
        Ring.BorderThickness = new Thickness(layout.Bezel);
        // WPF measures a border's corner radius along the middle of its stroke.
        Ring.CornerRadius = new CornerRadius(Math.Max(0, radius + RingOutside - layout.Bezel / 2));
    }

    /// <summary>Completes once the flash is on screen, so the video can be moved unseen behind it.</summary>
    public async Task ShowFlashAsync()
    {
        Flash.BeginAnimation(OpacityProperty, null);
        Flash.Opacity = 1;
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        // The transparent window reaches the screen with the next desktop frame.
        await Task.Delay(TimeSpan.FromMilliseconds(35));
    }

    public void HideFlash()
    {
        Flash.Opacity = 0;
        Flash.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, new Duration(TimeSpan.FromMilliseconds(220))) { FillBehavior = FillBehavior.Stop });
    }

    public void ShowBar(bool visible)
    {
        Bar.IsHitTestVisible = visible;
        Bar.BeginAnimation(OpacityProperty, new DoubleAnimation(visible ? 1 : 0, FadeTime));
    }
}
