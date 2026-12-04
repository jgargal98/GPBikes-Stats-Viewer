using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;

namespace GpbStats.Api;

/// <summary>A request to the internal API: method, path without host, query and body.</summary>
public sealed record ApiRequest(string Method, string Path, IReadOnlyDictionary<string, string> Query, byte[] Body)
{
    /// <summary>From a method and a path with its query string, e.g. "/records/track?name=Monza".</summary>
    public static ApiRequest Parse(string method, string pathAndQuery, byte[]? body = null)
    {
        var at = pathAndQuery.IndexOf('?', StringComparison.Ordinal);
        var path = at < 0 ? pathAndQuery : pathAndQuery[..at];
        var parsed = HttpUtility.ParseQueryString(at < 0 ? "" : pathAndQuery[(at + 1)..]);
        var query = parsed.AllKeys.Where(k => k is not null).ToDictionary(k => k!, k => parsed[k]!);
        return new ApiRequest(method, path, query, body ?? []);
    }

    public string? QueryValue(string name) => Query.GetValueOrDefault(name);
}

/// <summary>An answer of the internal API.</summary>
public sealed record ApiResponse(int Status, string ContentType, byte[] Body)
{
    public static ApiResponse Json<T>(T value, JsonSerializerContext context) =>
        new(200, "application/json", JsonSerializer.SerializeToUtf8Bytes(value, typeof(T), context));

    public static ApiResponse NoContent() => new(204, "text/plain", []);

    public static ApiResponse Error(int status, string message) =>
        new(status, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(message));
}

/// <summary>A group of endpoints: answers the requests it knows, and returns null for the rest.</summary>
public interface IEndpoints
{
    ApiResponse? TryHandle(ApiRequest request);
}

/// <summary>
/// The internal API the interface calls (docs/adr/0002, 0009). It does not know about
/// WebView2: the window hands it each intercepted request and sends back the answer.
/// </summary>
public sealed class ApiRouter(IEnumerable<IEndpoints> endpoints)
{
    public ApiResponse Handle(ApiRequest request)
    {
        try
        {
            return endpoints.Select(e => e.TryHandle(request)).FirstOrDefault(r => r is not null)
                ?? ApiResponse.Error(404, $"No {request.Method} {request.Path}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return ApiResponse.Error(500, e.Message);
        }
    }
}
