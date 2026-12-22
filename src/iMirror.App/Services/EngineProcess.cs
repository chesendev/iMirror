using System.Diagnostics;
using System.IO;
using System.Text;
using iMirror.App.Native;
using iMirror.Core.Engine;

namespace iMirror.App.Services;

/// <summary>One run of uxplay.exe. Output is read on background tasks and never on the UI thread.</summary>
internal sealed class EngineProcess : IAsyncDisposable
{
    private readonly Process process;
    private readonly Task completion;

    private EngineProcess(Process process, Action<string> onLine, Action<int> onExited)
    {
        this.process = process;
        Id = process.Id;
        completion = PumpAsync(onLine, onExited);
    }

    public int Id { get; }

    public static EngineProcess Start(
        EngineInstallation engine, UxPlayOptions options, JobObject job, Action<string> onLine, Action<int> onExited)
    {
        var process = new Process { StartInfo = CreateStartInfo(engine, options) };
        try
        {
            process.Start();
            job.Assign(process);
        }
        catch
        {
            Kill(process);
            process.Dispose();
            throw;
        }

        return new EngineProcess(process, onLine, onExited);
    }

    /// <summary>Safe from any thread. The exit is reported like a crash.</summary>
    public void Kill() => Kill(process);

    public async ValueTask DisposeAsync()
    {
        Kill();
        await completion.ConfigureAwait(false);
        process.Dispose();
    }

    private static ProcessStartInfo CreateStartInfo(EngineInstallation engine, UxPlayOptions options)
    {
        var info = new ProcessStartInfo(engine.Executable, UxPlayArgsBuilder.Build(options))
        {
            WorkingDirectory = engine.BinDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        // A system-wide GStreamer install must not leak its plugins or settings into our engine (§10.3).
        var environment = info.Environment;
        foreach (string key in environment.Keys.Where(k => k.StartsWith("GST_", StringComparison.OrdinalIgnoreCase)).ToArray())
            environment.Remove(key);

        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        environment["PATH"] = string.Join(';', engine.BinDirectory, Path.Combine(windows, "System32"), windows,
            Path.Combine(windows, "System32", "Wbem"));
        environment["GST_PLUGIN_PATH_1_0"] = engine.PluginDirectory;
        environment["GST_PLUGIN_SYSTEM_PATH_1_0"] = "";
        environment["GST_REGISTRY_1_0"] = Path.Combine(AppPaths.LocalData, "gst-registry.bin");
        environment["GST_DEBUG_NO_COLOR"] = "1";
        environment["GST_DEBUG"] = "h264parse:4";
        return info;
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (InvalidOperationException)
        {
            // Never started, or already gone.
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Already terminating. The job object is the backstop.
        }
    }

    private async Task PumpAsync(Action<string> onLine, Action<int> onExited)
    {
        // Report the exit only after both streams are drained, so the last lines are not lost.
        await Task.WhenAll(ReadAsync(process.StandardOutput, onLine), ReadAsync(process.StandardError, onLine))
            .ConfigureAwait(false);
        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        onExited(process.ExitCode);
    }

    private static async Task ReadAsync(StreamReader reader, Action<string> onLine)
    {
        while (await reader.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is { } line) onLine(line);
    }
}
