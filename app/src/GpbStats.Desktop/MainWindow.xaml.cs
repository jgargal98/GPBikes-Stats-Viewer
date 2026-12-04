using System.IO;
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
        Loaded += async (_, _) => await StartAsync();
    }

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
