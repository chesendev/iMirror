namespace iMirror.Core.Layout;

/// <summary>Physical-pixel screen coordinate matching Win32 GetCursorPos.</summary>
public readonly record struct PixelPoint(int X, int Y);

/// <summary>Hover bar timing and hit-zone parameters (§9.5).</summary>
public sealed record HoverVisibilityOptions
{
    public static HoverVisibilityOptions Default { get; } = new();

    public double HoverZoneDip { get; init; } = 48.0;
    public TimeSpan HideDelay { get; init; } = TimeSpan.FromMilliseconds(600);
}

/// <summary>Snapshot of host, cursor, and focus state for one evaluation.</summary>
/// <param name="HasKeyboardNavigationFocus">
/// True only when focus is within the bar via keyboard or assistive technology.
/// Focus left by a mouse click must be false so the bar still hides.
/// </param>
/// <param name="IsHostShown">True when the host is visible and not minimized (not foreground).</param>
public readonly record struct HoverInput(
    TimeSpan Now,
    PixelPoint Cursor,
    PixelRect Host,
    PixelRect Bar,
    double DpiScale,
    bool HasKeyboardNavigationFocus,
    bool IsHostShown);

public enum HoverPhase { Hidden, Visible, PendingHide }

/// <summary>Immutable hover bar state driving click-through and fade transitions.</summary>
public readonly record struct HoverState(
    HoverPhase Phase,
    TimeSpan? HideAt,
    bool IsPollingEnabled)
{
    public static HoverState Initial { get; } = new(HoverPhase.Hidden, null, IsPollingEnabled: false);

    public bool IsVisible => Phase is HoverPhase.Visible or HoverPhase.PendingHide;
    public bool IsClickThrough => !IsVisible;
}

/// <summary>Pure timing and focus state machine for ChromeWindow's hover bar.</summary>
public static class HoverVisibilityModel
{
    /// <summary>Evaluates the next hover state.</summary>
    /// <remarks>
    /// Call on each 50 ms poll tick and whenever the host is shown, hidden,
    /// minimized, or restored; polling is off while hidden so ticks alone cannot resume it.
    /// </remarks>
    public static HoverState Evaluate(
        HoverState current,
        HoverInput input,
        HoverVisibilityOptions? options = null)
    {
        var opts = options ?? HoverVisibilityOptions.Default;
        if (opts.HoverZoneDip < 0 || !double.IsFinite(opts.HoverZoneDip))
            throw new ArgumentOutOfRangeException(nameof(options), "HoverZoneDip must be finite and non-negative.");
        if (opts.HideDelay < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "HideDelay cannot be negative.");

        if (!input.IsHostShown)
            return HoverState.Initial;

        PixelRect hoverZone = GetHoverZone(input.Host, input.DpiScale, opts.HoverZoneDip);
        bool engaged = input.HasKeyboardNavigationFocus
            || Contains(hoverZone, input.Cursor)
            || (current.IsVisible && Contains(input.Bar, input.Cursor));

        if (engaged)
            return new HoverState(HoverPhase.Visible, HideAt: null, IsPollingEnabled: true);

        if (!current.IsVisible)
            return new HoverState(HoverPhase.Hidden, HideAt: null, IsPollingEnabled: true);

        TimeSpan hideAt = current.HideAt ?? input.Now + opts.HideDelay;
        return input.Now >= hideAt
            ? new HoverState(HoverPhase.Hidden, HideAt: null, IsPollingEnabled: true)
            : new HoverState(HoverPhase.PendingHide, hideAt, IsPollingEnabled: true);
    }

    /// <summary>Top physical-pixel hover strip of the host window, clamped to host height.</summary>
    public static PixelRect GetHoverZone(PixelRect host, double dpiScale, double hoverZoneDip = 48.0)
    {
        int height = Math.Clamp(DpiMath.Pixels(hoverZoneDip, dpiScale), 0, Math.Max(0, host.Height));
        return new PixelRect(host.X, host.Y, host.Width, height);
    }

    private static bool Contains(PixelRect rect, PixelPoint point) =>
        rect.Width > 0 && rect.Height > 0
        && point.X >= rect.X && point.X < (long)rect.X + rect.Width
        && point.Y >= rect.Y && point.Y < (long)rect.Y + rect.Height;
}
