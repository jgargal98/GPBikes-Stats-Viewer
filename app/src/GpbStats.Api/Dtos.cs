using System.Text.Json;
using System.Text.Json.Serialization;

namespace GpbStats.Api;

// The API's contract with the interface. web/src/app/api/types.ts is generated from these
// records (ApiTypesTests), so a change here must be made there too or the tests fail.

/// <summary>One session in the list.</summary>
/// <param name="EventName">Identifies the session; also the key to delete it.</param>
/// <param name="Start">Local time, ISO 8601.</param>
/// <param name="Supported">False for plugin versions the app does not read.</param>
/// <param name="BestLap">Seconds, or null with no valid timed lap.</param>
public sealed record SessionDto(
    string EventName,
    string Track,
    string Bike,
    string? Start,
    string? Plugin,
    bool Supported,
    int Runs,
    int TimedLaps,
    double? BestLap,
    int Crashes);

/// <summary>A bike: id as the game names it, readable name, category.</summary>
public sealed record BikeDto(string Id, string Name, string Category);

/// <summary>What records.ini holds.</summary>
/// <param name="Source">The records.ini read, or null if the game has not written one yet.</param>
/// <param name="LatestTrack">Track of the most recent best.</param>
public sealed record RecordsDto(string? Source, int Count, IReadOnlyList<string> Tracks, string? LatestTrack,
    IReadOnlyList<string> Categories, IReadOnlyList<BikeDto> Bikes);

/// <summary>A personal best on a track. Time in seconds, SetAt in Unix seconds.</summary>
public sealed record RankedBestDto(string Bike, string Name, string Category, double Time, long SetAt);

/// <summary>A track's bests, fastest first; the ladder holds the fastest of each category.</summary>
/// <param name="DefaultA">Suggested bikes to compare: the fastest and the fastest of another category.</param>
public sealed record TrackRecordsDto(string Track, IReadOnlyList<RankedBestDto> Laps, IReadOnlyList<RankedBestDto> Ladder,
    string? DefaultA, string? DefaultB);

/// <summary>Both bikes on a track they share; Difference is A − B in seconds.</summary>
public sealed record DuelTrackDto(string Track, double TimeA, double TimeB, double Difference);

/// <summary>Two bikes over their common tracks, from where A is strongest to where it is weakest.</summary>
/// <param name="RelativeDifference">Mean of (A − B) / B, as a fraction.</param>
/// <param name="TracksA">Tracks with a best of bike A, in common or not.</param>
public sealed record DuelDto(string A, string B, IReadOnlyList<DuelTrackDto> Tracks, int WinsA, int WinsB,
    double AverageDifference, double RelativeDifference, int TracksA, int TracksB);

/// <summary>Body of PUT /categories/{bike}: a category, or null for the one from the bike's name.</summary>
public sealed record CategoryChoiceDto(string? Category);

/// <summary>How the interface looks: theme "system", "light" or "dark"; text size "small" to "x-large".</summary>
public sealed record AppearanceDto(string Theme, string TextSize);

/// <summary>JSON for the API: camelCase, generated at build time.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(List<SessionDto>))]
[JsonSerializable(typeof(RecordsDto))]
[JsonSerializable(typeof(TrackRecordsDto))]
[JsonSerializable(typeof(DuelDto))]
[JsonSerializable(typeof(CategoryChoiceDto))]
[JsonSerializable(typeof(AppearanceDto))]
public sealed partial class ApiJson : JsonSerializerContext;
