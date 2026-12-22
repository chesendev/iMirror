using System.IO;

namespace iMirror.App.Services;

public sealed record EngineInstallation(string Executable, string PluginDirectory, string Version)
{
    public string BinDirectory => Path.GetDirectoryName(Executable)!;
}

/// <summary>
/// Finds the separately built UxPlay engine. Releases ship it next to the app; a developer build finds it in
/// the repository root.
/// </summary>
public sealed class EngineLocator(string startDirectory)
{
    // A partial copy starts and then fails without a usable log line, so check the pieces the pipeline needs.
    private static readonly string[] Required =
    [
        "bin/uxplay.exe",
        "bin/libgstreamer-1.0-0.dll",
        "lib/gstreamer-1.0/libgstapp.dll",
        "lib/gstreamer-1.0/libgstcoreelements.dll",
        "lib/gstreamer-1.0/libgstd3d11.dll",
        "lib/gstreamer-1.0/libgstplayback.dll",
        "lib/gstreamer-1.0/libgstvideoparsersbad.dll",
        "lib/gstreamer-1.0/libgstwasapi.dll"
    ];

    public EngineInstallation? Find()
    {
        for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
        {
            bool isRepository = File.Exists(Path.Combine(directory.FullName, "iMirror.sln"));
            if (isRepository || directory.FullName == new DirectoryInfo(startDirectory).FullName)
            {
                string engine = Path.Combine(directory.FullName, "engine");
                if (Required.All(file => File.Exists(Path.Combine(engine, file))))
                {
                    return new EngineInstallation(
                        Path.GetFullPath(Path.Combine(engine, "bin", "uxplay.exe")),
                        Path.GetFullPath(Path.Combine(engine, "lib", "gstreamer-1.0")),
                        ReadVersion(Path.Combine(engine, "ENGINE_VERSION.txt")));
                }
            }

            if (isRepository) return null;
        }

        return null;
    }

    private static string ReadVersion(string file)
    {
        const string prefix = "Version:";
        string? line = File.Exists(file)
            ? File.ReadLines(file).FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal))
            : null;
        return line is null ? "unknown" : line[prefix.Length..].Trim();
    }
}
