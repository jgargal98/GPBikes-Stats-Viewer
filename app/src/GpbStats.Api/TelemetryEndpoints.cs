using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;
using GpbStats.Core.Tracks;
using GpbStats.Infrastructure.Telemetry;

namespace GpbStats.Api;

/// <summary>
/// GET /telemetry/tracks, GET /telemetry/laps?track=, GET /telemetry/map?track=,
/// GET /telemetry/lap?track=&amp;id= (binary).
/// </summary>
public sealed class TelemetryEndpoints(TelemetryStore store) : IEndpoints
{
    public ApiResponse? TryHandle(ApiRequest request) => (request.Method, request.Path) switch
    {
        ("GET", "/telemetry/tracks") => ApiResponse.Json(
            store.Tracks().Select(t => new TelemetryTrackDto(t.Venue, t.Laps, t.LastRidden)).ToList(), ApiJson.Default),
        ("GET", "/telemetry/laps") => Laps(request.QueryValue("track")),
        ("GET", "/telemetry/map") => Map(request.QueryValue("track")),
        ("GET", "/telemetry/lap") => Lap(request.QueryValue("track"), request.QueryValue("id")),
        _ => null,
    };

    private ApiResponse Laps(string? venue)
    {
        if (string.IsNullOrEmpty(venue) || store.Load(venue) is not { } data)
        {
            return ApiResponse.Error(404, $"No telemetry on {venue}");
        }

        var track = data.Track;
        bool Counts(RunLap l) =>
            !l.Lap.Invalid && !data.BadSectors(l).Any(b => b) && track.SectorTimes(l.Run, l.Lap).All(double.IsFinite);
        var (a, b) = LapPair.Default(data.Laps, Counts);

        // Sessions as the rider sees them, newest first, each with its runs in order
        var sessions = data.Laps.GroupBy(l => l.Run.Event)
            .Select(e => new TelemetrySessionDto(
                e.Key,
                e.First().Run.EventStart,
                e.First().Run.Vehicle,
                e.GroupBy(l => l.Run.Number).OrderBy(r => r.Key).Select(r => ToDto(r.First().Run, r.Select(l => l.Lap), track, Counts)).ToList()))
            .OrderByDescending(s => s.EventName, StringComparer.Ordinal)
            .ToList();
        return ApiResponse.Json(
            new TrackLapsDto(track.Venue, track.Length, LapResampler.Step, track.SectorBoundaries, sessions, a, b), ApiJson.Default);
    }

    private ApiResponse Map(string? venue)
    {
        if (string.IsNullOrEmpty(venue) || store.Load(venue) is not { Model: { } model } data)
        {
            return ApiResponse.Error(404, $"No track model of {venue}");
        }

        return ApiResponse.Json(
            new TrackMapDto(venue, LapResampler.Step, model.Centre.X, model.Centre.Y,
                model.Source == CentreLineSource.Game ? "game" : "laps", model.HalfWidth, model.TrackSurfaces is not null,
                data.Track.SectorBoundaries, data.Track.SpeedTrapDistance),
            ApiJson.Default);
    }

    private ApiResponse Lap(string? venue, string? id)
    {
        if (string.IsNullOrEmpty(venue) || string.IsNullOrEmpty(id) || store.Load(venue) is not { } data ||
            data.Resampled(id) is not { } lap)
        {
            return ApiResponse.Error(404, $"No lap {id} on {venue}");
        }

        // Off track goes with the lap's channels, so the interface never applies the rule itself
        return new ApiResponse(200, LapBinary.ContentType, LapBinary.Encode(id, lap, data.Model?.OffTrack(lap)));
    }

    private static TelemetryRunDto ToDto(Run run, IEnumerable<Lap> laps, Track track, Func<RunLap, bool> counts)
    {
        var c = run.Conditions;
        return new TelemetryRunDto(
            run.Number,
            run.RunStart,
            new ConditionsDto(c.Session.ToString(), c.Weather.ToString(), c.AirTemperature, c.TrackTemperature, c.Setup?.Name, c.Setup?.Modified ?? false),
            laps.Select(l => new TelemetryLapDto(
                l.Id, l.Number, l.Time, l.Invalid, l.Crashed, l.CutShort, counts(new RunLap(run, l)),
                track.SectorTimes(run, l).Select(t => double.IsFinite(t) ? t : (double?)null).ToList(),
                Ecu(l.Ecu?.From), Ecu(l.Ecu?.To), l.SpeedTrap?.Kmh)).ToList());
    }

    private static EcuDto? Ecu(Core.Gpbstats.EcuSettings? e) => e is null ? null : new EcuDto(e.Map, e.Tc, e.Eb, e.Aw);
}
