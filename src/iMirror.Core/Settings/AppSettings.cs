using System.Collections.Immutable;
using iMirror.Core.Layout;

namespace iMirror.Core.Settings;

/// <summary>What the app remembers between launches.</summary>
public sealed record AppSettings
{
    public SizePreset Size { get; init; } = SizePreset.Medium;

    public bool IsPinned { get; init; }

    public bool IsMuted { get; init; }

    /// <summary>The "still running" message is only useful the first time.</summary>
    public bool IsTrayHintShown { get; init; }

    /// <summary>Name of the monitor the window was last on.</summary>
    public string? LastMonitor { get; init; }

    /// <summary>
    /// Window center per monitor, in physical pixels. The center survives rotation and size changes; a corner
    /// would not.
    /// </summary>
    public ImmutableDictionary<string, PixelPoint> Centers { get; init; } = ImmutableDictionary<string, PixelPoint>.Empty;

    public AppSettings WithPosition(string monitor, PixelPoint center) =>
        monitor == LastMonitor && Centers.TryGetValue(monitor, out PixelPoint known) && known == center
            ? this
            : this with { LastMonitor = monitor, Centers = Centers.SetItem(monitor, center) };

    /// <summary>Repairs values that valid JSON can still get wrong, for example after a manual edit.</summary>
    public AppSettings Sanitized() => this with
    {
        Size = Enum.IsDefined(Size) ? Size : SizePreset.Medium,
        Centers = Centers ?? ImmutableDictionary<string, PixelPoint>.Empty
    };
}
