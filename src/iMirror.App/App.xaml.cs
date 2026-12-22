using System.IO;
using System.Windows;
using iMirror.App.Services;
using iMirror.App.ViewModels;
using iMirror.App.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace iMirror.App;

public partial class App : Application
{
    private IHost? host;
    private SingleInstance? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        instance = SingleInstance.TryAcquire();
        if (instance is null)
        {
            Shutdown();
            return;
        }

        host = BuildHost();
        var logger = host.Services.GetRequiredService<ILogger<App>>();
        DispatcherUnhandledException += (_, args) => logger.LogCritical(args.Exception, "Unhandled UI exception");

        MainWindow = host.Services.GetRequiredService<HostWindow>();
        var windows = host.Services.GetRequiredService<WindowLifetime>();
        windows.Start();
        host.Services.GetRequiredService<ChromeSync>().Show();
        host.Services.GetRequiredService<HoverBarController>().Start();
        host.Services.GetRequiredService<VideoPresenter>().Start();
        host.Services.GetRequiredService<ScreenshotService>().Start();
        host.Services.GetRequiredService<TrayIconService>().Start();
        host.Start();

        SessionEnding += (_, _) => windows.Quit();
        instance.OnShowRequested(() => Dispatcher.InvokeAsync(windows.Show));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (host is not null)
        {
            // Run on the thread pool: this thread's dispatcher is shutting down and cannot run continuations.
            Task.Run(() => host.StopAsync(TimeSpan.FromSeconds(3))).GetAwaiter().GetResult();
            host.Dispose();
        }

        instance?.Dispose();
        base.OnExit(e);
    }

    private IHost BuildHost()
    {
        // The current directory can be anything (for example System32), so never read settings from it.
        var builder = Host.CreateEmptyApplicationBuilder(new() { ContentRootPath = AppContext.BaseDirectory });
        builder.Services.AddSerilog(configuration => configuration
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .WriteTo.File(Path.Combine(AppPaths.Logs, "imirror-.log"),
                rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(new EngineLocator(AppContext.BaseDirectory));
        builder.Services.AddSingleton<UxPlayProcessService>();
        builder.Services.AddHostedService(services => services.GetRequiredService<UxPlayProcessService>());
        builder.Services.AddHostedService<AudioSessionService>();
        builder.Services.AddSingleton<SettingsStore>();
        builder.Services.AddSingleton(Dispatcher);
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<HostWindow>();
        builder.Services.AddSingleton<ChromeWindow>();
        builder.Services.AddSingleton<ChromeSync>();
        builder.Services.AddSingleton<HoverBarController>();
        builder.Services.AddSingleton<WindowLifetime>();
        builder.Services.AddSingleton<ScreenshotService>();
        builder.Services.AddSingleton<TrayIconService>();
        builder.Services.AddSingleton<VideoWindowLocator>();
        builder.Services.AddSingleton<WindowEmbedder>();
        builder.Services.AddSingleton<EngineWatchdog>();
        builder.Services.AddSingleton<VideoPresenter>();
        return builder.Build();
    }
}
