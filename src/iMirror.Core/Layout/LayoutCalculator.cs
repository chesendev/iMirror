namespace iMirror.Core.Layout;

public enum SizePreset { Small, Medium, Large }
public readonly record struct VideoSize(int Width, int Height);
public readonly record struct PixelRect(int X, int Y, int Width, int Height);
public sealed record WindowLayout(PixelRect Host, PixelRect Chrome, int Radius, double Bezel);

/// <summary>Scale is monitor DPI divided by 96. Round half pixels away from zero.</summary>
public static class DpiMath
{
    public static int Pixels(double dip, double scale) =>
        checked((int)Math.Round(dip * Valid(scale), MidpointRounding.AwayFromZero));

    public static double Dips(int pixels, double scale) => pixels / Valid(scale);

    private static double Valid(double scale) => scale > 0 && double.IsFinite(scale)
        ? scale : throw new ArgumentOutOfRangeException(nameof(scale));
}

/// <summary>
/// Center on the selected work area. Keep the shadow visible on narrow monitors.
/// The corner radius follows the short side because rotating a phone does not change its corners.
/// </summary>
public static class LayoutCalculator
{
    public static WindowLayout Calculate(SizePreset preset, VideoSize video, PixelRect area, double scale)
    {
        if (video.Width <= 0 || video.Height <= 0) throw new ArgumentOutOfRangeException(nameof(video));
        int margin = DpiMath.Pixels(24, scale);
        if (area.Width <= 2L * margin || area.Height <= 2L * margin)
            throw new ArgumentOutOfRangeException(nameof(area));

        double fraction = preset switch
        {
            SizePreset.Small => .5,
            SizePreset.Medium => .7,
            SizePreset.Large => .9,
            _ => throw new ArgumentOutOfRangeException(nameof(preset))
        };
        double factor = video.Width > video.Height
            ? area.Width * fraction / video.Width : area.Height * fraction / video.Height;
        factor = Math.Min(factor, Math.Min((area.Width - 2 * margin) / (double)video.Width,
            (area.Height - 2 * margin) / (double)video.Height));
        int w = Math.Max(1, DpiMath.Pixels(video.Width * factor, 1));
        int h = Math.Max(1, DpiMath.Pixels(video.Height * factor, 1));
        int x = checked(area.X + (area.Width - w) / 2);
        int y = checked(area.Y + (area.Height - h) / 2);
        var host = new PixelRect(x, y, w, h);
        return ForHost(host, scale);
    }

    /// <summary>
    /// Same size as <see cref="Calculate"/>, but turned around the window's current center. Shifted when needed,
    /// so the phone and its shadow stay inside the work area.
    /// </summary>
    public static WindowLayout CalculateAround(
        SizePreset preset, VideoSize video, PixelRect area, double scale, PixelRect current)
    {
        WindowLayout centered = Calculate(preset, video, area, scale);
        PixelRect host = centered.Host;
        int margin = host.X - centered.Chrome.X;
        // Halve each size on its own. Halving the difference would drift a pixel with every odd size.
        int x = current.X + current.Width / 2 - host.Width / 2;
        int y = current.Y + current.Height / 2 - host.Height / 2;
        return ForHost(host with
        {
            X = Math.Clamp(x, area.X + margin, area.X + area.Width - margin - host.Width),
            Y = Math.Clamp(y, area.Y + margin, area.Y + area.Height - margin - host.Height)
        }, scale);
    }

    /// <summary>Everything that follows from where the host actually is, for example while it is dragged.</summary>
    public static WindowLayout ForHost(PixelRect host, double scale)
    {
        if (host.Width <= 0 || host.Height <= 0) throw new ArgumentOutOfRangeException(nameof(host));
        int margin = DpiMath.Pixels(24, scale);
        var chrome = new PixelRect(host.X - margin, host.Y - margin,
            host.Width + 2 * margin, host.Height + 2 * margin);
        return new(host, chrome, DpiMath.Pixels(.128 * Math.Min(host.Width, host.Height), 1), 3.5);
    }
}
