using System.IO;
using System.Reflection;

namespace GpbStats.Desktop.Web;

/// <summary>A file of the interface and how to serve it.</summary>
public sealed record WebAsset(string ContentType, byte[] Content);

/// <summary>The built Angular interface, embedded in the executable under "web/".</summary>
public sealed class WebAssets
{
    private const string Prefix = "web/";
    private const string Index = "index.html";

    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html; charset=utf-8",
        [".js"] = "text/javascript; charset=utf-8",
        [".css"] = "text/css; charset=utf-8",
        [".json"] = "application/json",
        [".svg"] = "image/svg+xml",
        [".ico"] = "image/x-icon",
        [".png"] = "image/png",
        [".woff2"] = "font/woff2",
    };

    private readonly Assembly _assembly = typeof(WebAssets).Assembly;
    private readonly HashSet<string> _names;

    public WebAssets()
    {
        _names = _assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).ToHashSet();
    }

    /// <summary>
    /// The file at a URL path. A path that is not a file (no extension) gets index.html, so
    /// the interface can handle its own routes.
    /// </summary>
    public WebAsset? TryGet(string urlPath)
    {
        var relative = Uri.UnescapeDataString(urlPath).TrimStart('/');
        if (relative.Length == 0 || !Path.HasExtension(relative))
        {
            relative = Index;
        }

        var name = Prefix + relative;
        if (!_names.Contains(name))
        {
            return null;
        }

        using var stream = _assembly.GetManifestResourceStream(name)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        var contentType = ContentTypes.GetValueOrDefault(Path.GetExtension(relative), "application/octet-stream");
        return new WebAsset(contentType, copy.ToArray());
    }
}
