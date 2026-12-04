using GpbStats.Core.Sessions;
using GpbStats.Infrastructure.Sessions;

namespace GpbStats.Api;

/// <summary>GET /sessions, DELETE /sessions/{name}.</summary>
public sealed class SessionsEndpoints(SessionFolder sessions) : IEndpoints
{
    private const string Path = "/sessions";

    public ApiResponse? TryHandle(ApiRequest request) => (request.Method, request.Path) switch
    {
        ("GET", Path) => ApiResponse.Json(sessions.List().Select(ToDto).ToList(), ApiJson.Default),
        ("DELETE", var p) when p.StartsWith(Path + "/", StringComparison.Ordinal) => Delete(Uri.UnescapeDataString(p[(Path.Length + 1)..])),
        _ => null,
    };

    private ApiResponse Delete(string eventName)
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
