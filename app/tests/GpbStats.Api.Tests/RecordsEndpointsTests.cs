using System.Text;
using System.Text.Json;
using GpbStats.Infrastructure.Choices;
using GpbStats.Infrastructure.Records;
using GpbStats.Tests.Support;
using Microsoft.Extensions.Options;

namespace GpbStats.Api.Tests;

public sealed class RecordsEndpointsTests : IDisposable
{
    private const string Adr = "ADR Motor Speedway v1.0";

    private readonly string _folder = Directory.CreateTempSubdirectory("gpbstats-records-").FullName;
    private readonly ApiRouter _api;

    public RecordsEndpointsTests()
    {
        // A profile folder with the reference records.ini, as the game lays it out
        var profile = Directory.CreateDirectory(Path.Combine(_folder, "profiles", "unnamedProfile")).FullName;
        File.Copy(Path.Combine(ReferencePaths.Reference, "fixtures", "records.ini"), Path.Combine(profile, "records.ini"));
        var records = new RecordsFile(Options.Create(new RecordsOptions { ProfilesFolder = Path.Combine(_folder, "profiles") }));
        var choices = new UserChoices(Options.Create(new UserChoicesOptions { Path = Path.Combine(_folder, "choices.json") }));
        _api = new ApiRouter([new RecordsEndpoints(records, choices)]);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_summary_lists_tracks_bikes_and_where_it_read_them()
    {
        using var json = Get("/records");
        var root = json.RootElement;

        Assert.Equal(158, root.GetProperty("count").GetInt32());
        Assert.EndsWith("records.ini", root.GetProperty("source").GetString(), StringComparison.Ordinal);
        Assert.Contains(root.GetProperty("tracks").EnumerateArray(), t => t.GetString() == Adr);
        var bike = root.GetProperty("bikes").EnumerateArray().Single(b => b.GetProperty("id").GetString() == "Yamaha_YZF-R1M_2021");
        Assert.Equal("Yamaha YZF-R1M 2021", bike.GetProperty("name").GetString());
        Assert.Equal("Stock superbike", bike.GetProperty("category").GetString());
    }

    [Fact]
    public void A_track_has_its_bests_ladder_and_a_pair_to_compare()
    {
        using var json = Get("/records/track?name=" + Uri.EscapeDataString(Adr));
        var root = json.RootElement;

        var times = root.GetProperty("laps").EnumerateArray().Select(l => l.GetProperty("time").GetDouble()).ToList();
        Assert.Equal(times.Order(), times);
        Assert.Equal(times[0], root.GetProperty("ladder")[0].GetProperty("time").GetDouble());
        Assert.NotEqual(root.GetProperty("defaultA").GetString(), root.GetProperty("defaultB").GetString());
    }

    [Fact]
    public void A_duel_needs_two_different_bikes() =>
        Assert.Equal(400, _api.Handle(ApiRequest.Parse("GET", "/records/duel?a=X&b=X")).Status);

    [Fact]
    public void A_category_set_by_the_rider_is_kept_and_can_be_undone()
    {
        Assert.Equal(204, Put("/categories/Yamaha_YZF-R1M_2021", """{"category":"MotoGP"}""").Status);
        Assert.Equal("MotoGP", CategoryOf("Yamaha_YZF-R1M_2021"));

        Assert.Equal(204, Put("/categories/Yamaha_YZF-R1M_2021", """{"category":null}""").Status);
        Assert.Equal("Stock superbike", CategoryOf("Yamaha_YZF-R1M_2021"));
    }

    [Theory]
    [InlineData("""{"category":"Tractors"}""")]
    [InlineData("not json")]
    public void Unknown_categories_and_bad_bodies_are_refused(string body) =>
        Assert.Equal(400, Put("/categories/Yamaha_YZF-R1M_2021", body).Status);

    [Fact]
    public void Without_records_ini_there_are_no_records()
    {
        var empty = new ApiRouter([new RecordsEndpoints(
            new RecordsFile(Options.Create(new RecordsOptions { ProfilesFolder = Path.Combine(_folder, "nope") })),
            new UserChoices(Options.Create(new UserChoicesOptions { Path = Path.Combine(_folder, "c.json") })))]);

        using var json = JsonDocument.Parse(empty.Handle(ApiRequest.Parse("GET", "/records")).Body);

        Assert.Equal(0, json.RootElement.GetProperty("count").GetInt32());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("source").ValueKind);
    }

    private string CategoryOf(string bike)
    {
        using var json = Get("/records");
        return json.RootElement.GetProperty("bikes").EnumerateArray()
            .Single(b => b.GetProperty("id").GetString() == bike).GetProperty("category").GetString()!;
    }

    private JsonDocument Get(string path)
    {
        var response = _api.Handle(ApiRequest.Parse("GET", path));
        Assert.Equal(200, response.Status);
        return JsonDocument.Parse(response.Body);
    }

    private ApiResponse Put(string path, string body) => _api.Handle(ApiRequest.Parse("PUT", path, Encoding.UTF8.GetBytes(body)));
}
