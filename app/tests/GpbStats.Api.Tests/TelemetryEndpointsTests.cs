using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using GpbStats.Core.Laps;
using GpbStats.Core.Tracks;
using GpbStats.Infrastructure.Sessions;
using GpbStats.Infrastructure.Telemetry;
using GpbStats.Tests.Support;
using Microsoft.Extensions.Options;

namespace GpbStats.Api.Tests;

public sealed class TelemetryEndpointsTests : IDisposable
{
    private const string Monza = "Monza 1.7";
    private const string BestMonzaLap = "2026-12-02_18-07-42.jsonl#r1#3";

    private readonly SessionFolderFixture _folder = new();
    private readonly TelemetryStore _store;
    private readonly ApiRouter _api;

    public TelemetryEndpointsTests()
    {
        var sessions = new SessionFolder(Options.Create(new SessionFolderOptions { Path = _folder.Path }), new FakeRecycleBin());
        _store = new TelemetryStore(sessions);
        _api = new ApiRouter([new TelemetryEndpoints(_store)]);
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Tracks_with_laps_come_most_recently_ridden_first()
    {
        using var json = Get("/telemetry/tracks");
        var venues = json.RootElement.EnumerateArray().Select(t => t.GetProperty("venue").GetString()).ToList();

        Assert.Equal(["Twin Ring Motegi - GP Layout", "Misano World Circuit Marco Simoncelli v1.0", Monza], venues);
    }

    [Fact]
    public void A_track_lists_its_laps_by_session_and_run_and_opens_on_the_best()
    {
        using var json = Get("/telemetry/laps?track=" + Uri.EscapeDataString(Monza));
        var root = json.RootElement;

        var sessions = root.GetProperty("sessions").EnumerateArray().ToList();
        Assert.Equal(["2026-12-02_19-48-32.jsonl", "2026-12-02_18-07-42.jsonl", "2026-12-02_16-36-43.jsonl"],
            sessions.Select(s => s.GetProperty("eventName").GetString()));
        Assert.Equal(2, sessions[2].GetProperty("runs").GetArrayLength());
        Assert.Equal(BestMonzaLap, root.GetProperty("defaultA").GetString());
        Assert.NotEqual(BestMonzaLap, root.GetProperty("defaultB").GetString());

        var setup = sessions[1].GetProperty("runs")[0].GetProperty("conditions");
        Assert.Equal("Yamaha YZF-R1M 2021", setup.GetProperty("setup").GetString());
        Assert.True(setup.GetProperty("setupModified").GetBoolean());
        Assert.Equal("Testing", setup.GetProperty("session").GetString());
    }

    [Fact]
    public void A_lap_comes_as_binary_with_every_channel()
    {
        var response = _api.Handle(ApiRequest.Parse("GET", $"/telemetry/lap?track={Uri.EscapeDataString(Monza)}&id={Uri.EscapeDataString(BestMonzaLap)}"));
        Assert.Equal(200, response.Status);
        Assert.Equal(LapBinary.ContentType, response.ContentType);

        var (header, arrays) = Decode(response.Body);
        var expected = _store.Load(Monza)!.Resampled(BestMonzaLap)!;
        Assert.Equal(expected.Points, header.GetProperty("points").GetInt32());
        // Time, every channel and where the lap was off track
        Assert.Equal(expected.Channels.Count + 2, arrays.Count);
        Assert.Equal("off", header.GetProperty("channels").EnumerateArray().Last().GetString());
        Assert.Equal((float)expected.Time[1000], arrays[0][1000]);
        var speed = header.GetProperty("channels").EnumerateArray().Select(c => c.GetString()).ToList().IndexOf("speed") + 1;
        Assert.Equal((float)expected.Channels["speed"][1000], arrays[speed][1000]);
    }

    [Fact]
    public void The_games_valid_best_counts_while_a_lap_that_ran_wide_does_not()
    {
        using var json = Get("/telemetry/laps?track=" + Uri.EscapeDataString(Monza));
        var laps = json.RootElement.GetProperty("sessions").EnumerateArray()
            .SelectMany(s => s.GetProperty("runs").EnumerateArray())
            .SelectMany(r => r.GetProperty("laps").EnumerateArray())
            .ToDictionary(l => l.GetProperty("id").GetString()!, l => l.GetProperty("counts").GetBoolean());

        Assert.True(laps[BestMonzaLap]);
        Assert.False(laps["2026-12-02_18-07-42.jsonl#r1#2"]);
    }

    [Fact]
    public void The_map_has_the_games_centre_line_sectors_and_speed_trap()
    {
        using var json = Get("/telemetry/map?track=" + Uri.EscapeDataString(Monza));
        var map = json.RootElement;

        Assert.Equal("game", map.GetProperty("centreSource").GetString());
        Assert.True(map.GetProperty("surfaceData").GetBoolean());
        Assert.Equal(map.GetProperty("centreX").GetArrayLength(), _store.Load(Monza)!.Resampled(BestMonzaLap)!.Points);
        Assert.InRange(map.GetProperty("halfWidth").GetDouble(), 4, 10);
        Assert.InRange(map.GetProperty("speedTrap").GetDouble(), 4500, 4600);
        Assert.Equal(5, map.GetProperty("sectorBoundaries").GetArrayLength());
    }

    [Theory]
    [InlineData("/telemetry/laps?track=Nowhere")]
    [InlineData("/telemetry/map?track=Nowhere")]
    [InlineData("/telemetry/lap?track=Monza%201.7&id=nope")]
    [InlineData("/telemetry/lap?id=nope")]
    public void Unknown_tracks_and_laps_are_not_found(string path) =>
        Assert.Equal(404, _api.Handle(ApiRequest.Parse("GET", path)).Status);

    [Fact]
    public void A_track_is_read_again_when_one_of_its_files_changes()
    {
        var first = _store.Load(Monza);
        Assert.Same(first, _store.Load(Monza));

        File.AppendAllText(Path.Combine(_folder.Path, "2026-12-02_18-07-42.jsonl"), "\n");

        Assert.NotSame(first, _store.Load(Monza));
    }

    private JsonDocument Get(string path)
    {
        var response = _api.Handle(ApiRequest.Parse("GET", path));
        Assert.Equal(200, response.Status);
        return JsonDocument.Parse(response.Body);
    }

    private static (JsonElement Header, List<float[]> Arrays) Decode(byte[] body)
    {
        var headerLength = BinaryPrimitives.ReadInt32LittleEndian(body);
        Assert.Equal(0, headerLength % 4);
        var header = JsonDocument.Parse(Encoding.UTF8.GetString(body, 4, headerLength)).RootElement.Clone();
        var points = header.GetProperty("points").GetInt32();
        List<float[]> arrays = [];
        for (var at = 4 + headerLength; at < body.Length; at += 4 * points)
        {
            arrays.Add(Enumerable.Range(0, points).Select(i => BinaryPrimitives.ReadSingleLittleEndian(body.AsSpan(at + (4 * i)))).ToArray());
        }

        return (header, arrays);
    }
}
