using System.Text;
using System.Text.Json;
using GpbStats.Infrastructure.Sessions;
using GpbStats.Tests.Support;
using Microsoft.Extensions.Options;

namespace GpbStats.Api.Tests;

public sealed class SessionsEndpointsTests : IDisposable
{
    private readonly SessionFolderFixture _folder = new();
    private readonly FakeRecycleBin _recycleBin = new();
    private readonly ApiRouter _api;

    public SessionsEndpointsTests()
    {
        var sessions = new SessionFolder(Options.Create(new SessionFolderOptions { Path = _folder.Path }), _recycleBin);
        _api = new ApiRouter([new SessionsEndpoints(sessions)]);
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Lists_sessions_as_camel_case_json()
    {
        var response = _api.Handle(ApiRequest.Parse("GET", "/sessions"));

        Assert.Equal(200, response.Status);
        Assert.Equal("application/json", response.ContentType);
        using var json = JsonDocument.Parse(response.Body);
        var misano = json.RootElement.EnumerateArray().Single(s => s.GetProperty("eventName").GetString() == "2026-12-03_12-11-17.jsonl");
        Assert.Equal(100.417, misano.GetProperty("bestLap").GetDouble());
        Assert.Equal(2, misano.GetProperty("runs").GetInt32());
    }

    [Fact]
    public void Deletes_a_session()
    {
        var response = _api.Handle(ApiRequest.Parse("DELETE", "/sessions/2026-12-03_12-43-07.jsonl"));

        Assert.Equal(204, response.Status);
        Assert.Contains("2026-12-03_12-43-07.csv", _recycleBin.Sent);
    }

    [Fact]
    public void Deleting_an_unknown_session_is_not_found() =>
        Assert.Equal(404, _api.Handle(ApiRequest.Parse("DELETE", "/sessions/2020-01-01_00-00-00.jsonl")).Status);

    [Fact]
    public void Deleting_with_a_path_in_the_name_is_refused()
    {
        var response = _api.Handle(ApiRequest.Parse("DELETE", "/sessions/..%2F..%2Fwin.ini"));

        Assert.Equal(400, response.Status);
        Assert.Empty(_recycleBin.Sent);
    }

    [Theory]
    [InlineData("GET", "/nothing")]
    [InlineData("POST", "/sessions")]
    public void Unknown_routes_are_not_found(string method, string path)
    {
        var response = _api.Handle(ApiRequest.Parse(method, path));

        Assert.Equal(404, response.Status);
        Assert.Contains(path, Encoding.UTF8.GetString(response.Body), StringComparison.Ordinal);
    }
}
