using System.IO;
using System.Reflection;
using System.Windows;
using GpbStats.Desktop.Web;
using Microsoft.Web.WebView2.Core;

namespace GpbStats.Desktop;

/// <summary>The app window: a WebView2 showing the interface, wired up by <see cref="WebHost"/>.</summary>
public partial class MainWindow : Window
{
    private readonly WebHost _host;

    public MainWindow(WebHost host)
    {
        _host = host;
        InitializeComponent();
        Title = $"{Title} {Version}";
        Loaded += async (_, _) => await StartAsync();
    }

    /// <summary>The app's version, from the release it was built for ("0.0.0-dev" for local builds).</summary>
    private static string Version =>
        typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

    private async Task StartAsync()
    {
        try
        {
            // The browser profile lives with the app's data, not next to the executable
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(App.DataFolder, "WebView2"));
            await Browser.EnsureCoreWebView2Async(environment);
            _host.Attach(Browser.CoreWebView2);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show(this,
                "This app needs the Microsoft Edge WebView2 Runtime, which comes with Windows 10 and 11. Install it from Microsoft and start the app again.",
                Title, MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
        }
    }
}
