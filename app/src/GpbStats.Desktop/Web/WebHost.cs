using System.IO;
using System.Text;
using GpbStats.Api;
using GpbStats.Infrastructure.Records;
using GpbStats.Infrastructure.Sessions;
using Microsoft.Web.WebView2.Core;

namespace GpbStats.Desktop.Web;

/// <summary>
/// Serves the interface and the internal API to the WebView2 by intercepting its requests
/// (docs/adr/0002): nothing listens on a port. Both live on one origin, so the interface
/// calls the API with relative URLs and no CORS.
/// </summary>
public sealed class WebHost(WebAssets assets, ApiRouter api, SessionFolderWatcher sessions, RecordsWatcher records)
{
    /// <summary>The app's origin. Set GPBSTATS_WEB_URL (e.g. http://localhost:4200) to use ng serve instead.</summary>
    private const string AppOrigin = "https://app.gpbstats";
    private const string ApiPrefix = "/api";

    private static readonly string Origin = Environment.GetEnvironmentVariable("GPBSTATS_WEB_URL")?.TrimEnd('/') ?? AppOrigin;

    public void Attach(CoreWebView2 web)
    {
        // With ng serve the interface comes from it; the API is still answered here
        if (Origin == AppOrigin)
        {
            web.AddWebResourceRequestedFilter(AppOrigin + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        }
        else
        {
            web.AddWebResourceRequestedFilter(Origin + ApiPrefix + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        }

        web.WebResourceRequested += (_, e) => e.Response = Answer(web.Environment, e.Request);

        // Tell the interface what changed on disk; the watchers run off the UI thread
        var dispatcher = System.Windows.Application.Current.Dispatcher;
        void Notify(string type) => dispatcher.BeginInvoke(() => web.PostWebMessageAsJson($$"""{"type":"{{type}}"}"""));
        sessions.Changed += (_, _) => Notify("sessions-changed");
        records.Changed += (_, _) => Notify("records-changed");

        web.Settings.AreDevToolsEnabled = Origin != AppOrigin;
        web.Settings.IsStatusBarEnabled = false;
        web.Navigate(Origin + "/");
    }

    private CoreWebView2WebResourceResponse Answer(CoreWebView2Environment environment, CoreWebView2WebResourceRequest request)
    {
        var uri = new Uri(request.Uri);
        var path = uri.AbsolutePath;
        if (path.StartsWith(ApiPrefix + "/", StringComparison.Ordinal))
        {
            var response = api.Handle(ApiRequest.Parse(request.Method, uri.PathAndQuery[ApiPrefix.Length..], ReadBody(request)));
            return Respond(environment, response.Status, response.ContentType, response.Body);
        }

        return assets.TryGet(path) is { } asset
            ? Respond(environment, 200, asset.ContentType, asset.Content)
            : Respond(environment, 404, "text/plain", Encoding.UTF8.GetBytes("Not found"));
    }

    private static byte[] ReadBody(CoreWebView2WebResourceRequest request)
    {
        if (request.Content is null)
        {
            return [];
        }

        using var copy = new MemoryStream();
        request.Content.CopyTo(copy);
        return copy.ToArray();
    }

    private static CoreWebView2WebResourceResponse Respond(CoreWebView2Environment environment, int status, string contentType, byte[] body) =>
        environment.CreateWebResourceResponse(new MemoryStream(body), status, ReasonOf(status), $"Content-Type: {contentType}");

    private static string ReasonOf(int status) => status switch
    {
        200 => "OK",
        204 => "No Content",
        400 => "Bad Request",
        404 => "Not Found",
        _ => "Error",
    };
}
