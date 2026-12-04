using System.Text.Json;
using System.Text.Json.Serialization;
using GpbStats.Core.Sessions;
using GpbStats.Infrastructure.Sessions;

namespace GpbStats.Api;

/// <summary>A request to the internal API: method and path (without host), e.g. GET /sessions.</summary>
public sealed record ApiRequest(string Method, string Path);

/// <summary>An answer of the internal API.</summary>
public sealed record ApiResponse(int Status, string ContentType, byte[] Body)
{
    public static ApiResponse Json<T>(T value, JsonSerializerContext context) =>
        new(200, "application/json", JsonSerializer.SerializeToUtf8Bytes(value, typeof(T), context));

    public static ApiResponse NoContent() => new(204, "text/plain", []);

    public static ApiResponse Error(int status, string message) =>
        new(status, "text/plain; charset=utf-8", System.Text.Encoding.UTF8.GetBytes(message));
}

/// <summary>
/// The internal API the interface calls (docs/adr/0002). It does not know about WebView2:
/// the window hands it each intercepted request and sends back the answer.
/// </summary>
public sealed class ApiRouter(SessionFolder sessions)
{
    private const string SessionsPath = "/sessions";

    public ApiResponse Handle(ApiRequest request)
    {
        try
        {
            return (request.Method, request.Path) switch
            {
                ("GET", SessionsPath) => ApiResponse.Json(sessions.List().Select(ToDto).ToList(), ApiJson.Default),
                ("DELETE", var path) when path.StartsWith(SessionsPath + "/", StringComparison.Ordinal) =>
                    DeleteSession(Uri.UnescapeDataString(path[(SessionsPath.Length + 1)..])),
                _ => ApiResponse.Error(404, $"No {request.Method} {request.Path}"),
            };
        }
        catch (IOException e)
        {
            return ApiResponse.Error(500, e.Message);
        }
        catch (UnauthorizedAccessException e)
        {
            return ApiResponse.Error(500, e.Message);
        }
    }

    private ApiResponse DeleteSession(string eventName)
    {
        try
        {
            return sessions.Delete(eventName) ? ApiResponse.NoContent() : ApiResponse.Error(404, $"No session {eventName}");
        }
        catch (ArgumentException e)
        {
            return ApiResponse.Error(400, e.Message);
        }
    }

    private static SessionDto ToDto(SessionSummary s) =>
        new(s.EventName, s.Track, s.Bike, s.Start, s.Plugin, s.Supported, s.Runs, s.TimedLaps, s.BestLap, s.Crashes);
}
