using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using iMirror.Core.Settings;
using Microsoft.Extensions.Logging;

namespace iMirror.App.Services;

/// <summary>Loads settings once and writes changes shortly after they happen.</summary>
public sealed class SettingsStore : IDisposable
{
    // Dragging the window changes the position many times a second.
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private readonly Lock gate = new();
    private readonly string file;
    private readonly ILogger<SettingsStore> logger;
    private readonly ITimer timer;
    private AppSettings saved;

    public SettingsStore(TimeProvider time, ILogger<SettingsStore> logger)
    {
        file = Path.Combine(AppPaths.LocalData, "settings.json");
        this.logger = logger;
        Current = saved = Load();
        timer = time.CreateTimer(_ => Save(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public AppSettings Current { get; private set; }

    public void Update(Func<AppSettings, AppSettings> change)
    {
        lock (gate)
        {
            AppSettings next = change(Current);
            if (ReferenceEquals(next, Current)) return;
            Current = next;
            timer.Change(SaveDelay, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        timer.Dispose();
        Save();
    }

    private AppSettings Load()
    {
        try
        {
            return (JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file), Json) ?? new AppSettings()).Sanitized();
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new AppSettings();
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Settings could not be read ({Reason}), using defaults", exception.GetType().Name);
            return new AppSettings();
        }
    }

    private void Save()
    {
        lock (gate)
        {
            if (ReferenceEquals(saved, Current)) return;
            try
            {
                // Replace the file in one step, so a crash while writing cannot leave half a file behind.
                Directory.CreateDirectory(AppPaths.LocalData);
                string temporary = file + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(Current, Json));
                File.Move(temporary, file, overwrite: true);
                saved = Current;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(exception, "Settings could not be saved");
            }
        }
    }
}
