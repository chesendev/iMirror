using System.IO;

namespace iMirror.App.Services;

internal static class AppPaths
{
    public static string LocalData { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "iMirror");

    public static string Logs { get; } = Path.Combine(LocalData, "logs");
}
