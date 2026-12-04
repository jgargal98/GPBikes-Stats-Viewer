using System.Text.Json;
using GpbStats.Core.Records;
using GpbStats.Infrastructure.Choices;
using GpbStats.Infrastructure.Records;

namespace GpbStats.Api;

/// <summary>
/// GET /records, GET /records/track?name=, GET /records/duel?a=&amp;b=, and
/// PUT /categories/{bike} with {"category": name or null}.
/// </summary>
public sealed class RecordsEndpoints(RecordsFile records, UserChoices choices) : IEndpoints
{
    private const string CategoriesPath = "/categories/";

    public ApiResponse? TryHandle(ApiRequest request) => (request.Method, request.Path) switch
    {
        ("GET", "/records") => Summary(),
        ("GET", "/records/track") => Track(request.QueryValue("name")),
        ("GET", "/records/duel") => Duel(request.QueryValue("a"), request.QueryValue("b")),
        ("PUT", var p) when p.StartsWith(CategoriesPath, StringComparison.Ordinal) =>
            SetCategory(Uri.UnescapeDataString(p[CategoriesPath.Length..]), request.Body),
        _ => null,
    };

    private RecordBook Book(out string? source)
    {
        var (path, bests) = records.Read();
        source = path;
        return new RecordBook(bests, new BikeCategories(choices.Categories));
    }

    private ApiResponse Summary()
    {
        var book = Book(out var source);
        var bikes = book.Bikes.Select(b => new BikeDto(b, BikeName(b), book.Categories.Of(b))).ToList();
        return ApiResponse.Json(new RecordsDto(source, book.Bests.Count, book.Tracks, book.LatestTrack, BikeCategories.All, bikes), ApiJson.Default);
    }

    private ApiResponse Track(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return ApiResponse.Error(400, "name is required");
        }

        var book = Book(out _);
        var (a, b) = book.DefaultPair(name);
        return ApiResponse.Json(
            new TrackRecordsDto(name, book.On(name).Select(ToDto).ToList(), book.Ladder(name).Select(ToDto).ToList(), a, b),
            ApiJson.Default);
    }

    private ApiResponse Duel(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a == b)
        {
            return ApiResponse.Error(400, "a and b must be two different bikes");
        }

        var book = Book(out _);
        var duel = book.Compare(a, b)!;
        int TracksWith(string bike) => book.Bests.Count(x => x.Bike == bike);
        var tracks = duel.Tracks.Select(t => new DuelTrackDto(t.Track, t.TimeA, t.TimeB, t.Difference)).ToList();
        return ApiResponse.Json(
            new DuelDto(a, b, tracks, duel.WinsA, duel.WinsB, duel.AverageDifference, duel.RelativeDifference, TracksWith(a), TracksWith(b)),
            ApiJson.Default);
    }

    private ApiResponse SetCategory(string bike, byte[] body)
    {
        CategoryChoiceDto? choice;
        try
        {
            choice = JsonSerializer.Deserialize(body, ApiJson.Default.CategoryChoiceDto);
        }
        catch (JsonException)
        {
            return ApiResponse.Error(400, "Expected {\"category\": name or null}");
        }

        if (choice?.Category is { } category && !BikeCategories.All.Contains(category))
        {
            return ApiResponse.Error(400, $"Unknown category {category}");
        }

        choices.SetCategory(bike, choice?.Category);
        return ApiResponse.NoContent();
    }

    private static RankedBestDto ToDto(RankedBest r) => new(r.Bike, BikeName(r.Bike), r.Category, r.Time, r.SetAt);

    // Bike ids use underscores for spaces
    private static string BikeName(string id) => id.Replace('_', ' ');
}
