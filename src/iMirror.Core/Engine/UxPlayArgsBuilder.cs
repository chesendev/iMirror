namespace iMirror.Core.Engine;

/// <summary>Receiver identity and opt-in engine diagnostics.</summary>
public sealed record UxPlayOptions(string Name = "iMirror", bool Diagnostics = false);

/// <summary>Builds individual ProcessStartInfo.ArgumentList entries, without shell quoting.</summary>
public static class UxPlayArgsBuilder
{
    /// <summary>Leave resolution negotiation to UxPlay and keep its single-client default.</summary>
    public static IReadOnlyList<string> Build(UxPlayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Name);
        if (options.Name.TrimStart().StartsWith('-') || options.Name.Any(char.IsControl))
        {
            throw new ArgumentException("Invalid receiver name.", nameof(options));
        }

        List<string> args =
        [
            "-n", options.Name, "-nh", "-p", "-fps", "60",
            "-vs", "d3d11videosink fullscreen-toggle-mode=none force-aspect-ratio=true",
            "-as", "wasapisink"
        ];
        if (options.Diagnostics)
        {
            args.Add("-FPSdata");
            args.Add("-d");
        }

        return args.AsReadOnly();
    }
}
