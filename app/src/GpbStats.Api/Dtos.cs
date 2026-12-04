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

/// <summary>A track with telemetry: timed laps on it and when it was last ridden (local ISO time).</summary>
public sealed record TelemetryTrackDto(string Venue, int Laps, string? LastRidden);

/// <summary>Conditions of a run. Session: Testing, Waiting, Practice, Qualifying, Warmup, Race or Unknown.</summary>
/// <param name="Setup">Setup file name, or null for the bike's default setup.</param>
/// <param name="SetupModified">The setup was changed after loading and not saved.</param>
public sealed record ConditionsDto(string Session, string Weather, double AirTemperature, double TrackTemperature, string? Setup, bool SetupModified);

/// <summary>Engine map and the levels of traction control, engine brake and anti-wheelie.</summary>
public sealed record EcuDto(string? Map, int Tc, int Eb, int Aw);

/// <summary>A timed lap.</summary>
/// <param name="Counts">Valid, not cut short and every sector timed: it can set a best.</param>
/// <param name="SectorTimes">Seconds; null for a sector that could not be timed.</param>
/// <param name="EcuStart">ECU settings when the lap started and when it ended; null if not recorded.</param>
/// <param name="SpeedTrap">The game's speed trap reading, km/h; null if none.</param>
public sealed record TelemetryLapDto(string Id, int Number, double Time, bool Invalid, bool Crashed, bool CutShort, bool Counts,
    IReadOnlyList<double?> SectorTimes, EcuDto? EcuStart, EcuDto? EcuEnd, double? SpeedTrap);

/// <summary>What the track map draws besides the laps.</summary>
/// <param name="CentreX">Centre line, one point every <paramref name="Step"/> metres from the finish line.</param>
/// <param name="CentreSource">"game" (the game's layout) or "laps" (average of the fastest clean laps).</param>
/// <param name="HalfWidth">Estimated half width of the track, metres.</param>
/// <param name="SurfaceData">Whether the laps say which surface each wheel is on, so off track is known.</param>
/// <param name="SpeedTrap">Where the speed trap is, metres; null if unknown.</param>
public sealed record TrackMapDto(string Venue, double Step, IReadOnlyList<double> CentreX, IReadOnlyList<double> CentreY,
    string CentreSource, double HalfWidth, bool SurfaceData, IReadOnlyList<double> SectorBoundaries, double? SpeedTrap);

/// <summary>One exit from the pits.</summary>
public sealed record TelemetryRunDto(int Number, string? Start, ConditionsDto Conditions, IReadOnlyList<TelemetryLapDto> Laps);

/// <summary>An event file, as the rider calls a session.</summary>
public sealed record TelemetrySessionDto(string EventName, string? Start, string Bike, IReadOnlyList<TelemetryRunDto> Runs);

/// <summary>Every timed lap on a track, by session and run, with the laps to open first.</summary>
/// <param name="Length">Track length the laps are resampled on, metres.</param>
/// <param name="Step">Metres between resampled points.</param>
/// <param name="SectorBoundaries">Fractions of the lap: 0, ..., 1.</param>
public sealed record TrackLapsDto(string Venue, double Length, double Step, IReadOnlyList<double> SectorBoundaries,
    IReadOnlyList<TelemetrySessionDto> Sessions, string? DefaultA, string? DefaultB);

/// <summary>Header of a binary lap (LapBinary): its channels, in the order their arrays follow.</summary>
public sealed record LapHeaderDto(string Id, int Points, double Step, double TrackLength, IReadOnlyList<string> Channels);

/// <summary>JSON for the API: camelCase, generated at build time.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(List<SessionDto>))]
[JsonSerializable(typeof(RecordsDto))]
[JsonSerializable(typeof(TrackRecordsDto))]
[JsonSerializable(typeof(DuelDto))]
[JsonSerializable(typeof(CategoryChoiceDto))]
[JsonSerializable(typeof(AppearanceDto))]
[JsonSerializable(typeof(List<TelemetryTrackDto>))]
[JsonSerializable(typeof(TrackMapDto))]
[JsonSerializable(typeof(TrackLapsDto))]
[JsonSerializable(typeof(LapHeaderDto))]
public sealed partial class ApiJson : JsonSerializerContext;
