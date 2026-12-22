using System.IO;

namespace iMirror.App.Services;

internal static class AppPaths
{
    /// <summary>IMIRROR_DATA points test runs somewhere else, so they leave the user's settings alone.</summary>
    public static string LocalData { get; } = Environment.GetEnvironmentVariable("IMIRROR_DATA") is { Length: > 0 } folder
        ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "iMirror");

    public static string Pictures { get; } = Environment.GetEnvironmentVariable("IMIRROR_PICTURES") is { Length: > 0 } folder
        ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "iMirror");

    public static string Logs { get; } = Path.Combine(LocalData, "logs");
}
