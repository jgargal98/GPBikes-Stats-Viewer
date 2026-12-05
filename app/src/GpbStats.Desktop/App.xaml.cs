using System.IO;
using System.Windows;
using GpbStats.Api;
using GpbStats.Desktop.Web;
using GpbStats.Infrastructure.Choices;
using GpbStats.Infrastructure.Records;
using GpbStats.Infrastructure.Sessions;
using GpbStats.Infrastructure.Telemetry;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GpbStats.Desktop;

/// <summary>Starts the app: settings, services and the main window.</summary>
public partial class App : Application
{
    /// <summary>The app's own folder: settings and the WebView2 profile.</summary>
    public static readonly string DataFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GpbStats");

    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // settings.json is optional: every setting has a default
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(DataFolder, "settings.json"), optional: true)
            .Build();

        var services = new ServiceCollection();
        services.Configure<SessionFolderOptions>(o =>
        {
            // A folder set in settings.json wins; then the plugin's own output_folder, when the
            // app sits inside the game folder; then the plugin's default
            if (PluginSettings.OutputFolder(PluginSettings.GameFolderAround(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar))) is { } folder)
            {
                o.Path = folder;
            }

            configuration.GetSection(SessionFolderOptions.Section).Bind(o);
        });
        services.Configure<RecordsOptions>(configuration.GetSection(RecordsOptions.Section));
        services.Configure<UserChoicesOptions>(o => o.Path = Path.Combine(DataFolder, "choices.json"));
        services.AddSingleton<IRecycleBin, WindowsRecycleBin>();
        services.AddSingleton<SessionFolder>();
        services.AddSingleton<SessionFolderWatcher>();
        services.AddSingleton<RecordsFile>();
        services.AddSingleton<RecordsWatcher>();
        services.AddSingleton<UserChoices>();
        services.AddSingleton<TelemetryStore>();
        services.AddSingleton<IEndpoints, SessionsEndpoints>();
        services.AddSingleton<IEndpoints, RecordsEndpoints>();
        services.AddSingleton<IEndpoints, AppearanceEndpoints>();
        services.AddSingleton<IEndpoints, TelemetryEndpoints>();
        services.AddSingleton<ApiRouter>();
        services.AddSingleton<WebAssets>();
        services.AddSingleton<WebHost>();
        services.AddSingleton<MainWindow>();
        _services = services.BuildServiceProvider();

        _services.GetRequiredService<MainWindow>().Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
