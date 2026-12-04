using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using GpbStats.Core.Analysis;
using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;
using GpbStats.Core.Tracks;
using GpbStats.Infrastructure.Choices;
using GpbStats.Infrastructure.Telemetry;

namespace GpbStats.Api;

/// <summary>
/// GET /telemetry/tracks; for a track (?track=, and ?sectors= for equal-length sectors where
/// the game recorded no splits): GET /telemetry/laps, /telemetry/map, /telemetry/lap?id=
/// (binary; an ideal lap's id works too), /telemetry/corners?a=&amp;b=, /telemetry/crashes.
/// PUT /telemetry/excluded and /telemetry/sector keep the rider's choices.
/// </summary>
public sealed class TelemetryEndpoints(TelemetryStore store, UserChoices choices) : IEndpoints
{
    // Sector counts the rider can pick where the game recorded no splits
    private static readonly int[] EqualSectorCounts = [3, 4, 5, 6, 8];

    public ApiResponse? TryHandle(ApiRequest request) => (request.Method, request.Path) switch
    {
        ("GET", "/telemetry/tracks") => ApiResponse.Json(
            store.Tracks().Select(t => new TelemetryTrackDto(t.Venue, t.Laps, t.LastRidden)).ToList(), ApiJson.Default),
        ("GET", "/telemetry/laps") => WithLaps(request, Laps),
        ("GET", "/telemetry/map") => WithLaps(request, Map),
        ("GET", "/telemetry/lap") => WithLaps(request, laps => Lap(laps, request.QueryValue("id"))),
        ("GET", "/telemetry/corners") => WithLaps(request, laps => CornersOf(laps, request.QueryValue("a"), request.QueryValue("b"))),
        ("GET", "/telemetry/crashes") => WithLaps(request, CrashesOf),
        ("PUT", "/telemetry/excluded") => Change(request.Body, ApiJson.Default.ExcludedLapDto, e => choices.SetExcluded(e.LapId, e.Excluded)),
        ("PUT", "/telemetry/sector") => Change(request.Body, ApiJson.Default.SectorChoiceDto,
            c => choices.SetSector(LapChoices.SectorKey(c.LapId, c.SectorCount, c.Sector), c.LeftOut)),
        _ => null,
    };

    // The track's laps judged with the rider's choices
    private ApiResponse WithLaps(ApiRequest request, Func<TrackLaps, ApiResponse> handle)
    {
        var venue = request.QueryValue("track");
        if (string.IsNullOrEmpty(venue) || store.Load(venue) is not { } data)
        {
            return ApiResponse.Error(404, $"No telemetry on {venue}");
        }

        var sectors = int.TryParse(request.QueryValue("sectors"), out var s) && EqualSectorCounts.Contains(s) ? s : Track.FallbackSectors;
        return handle(data.Judge(choices.Laps, sectors));
    }

    private static ApiResponse Laps(TrackLaps laps)
    {
        var track = laps.Track;
        var (a, b) = LapPair.Default(laps.Laps.Select(l => new RunLap(l.Run, l.Lap)).ToList(), l => laps.Counts(laps.Lap(l.Lap.Id)!));

        // Sessions as the rider sees them, newest first, each with its runs in order
        var sessions = laps.Laps.GroupBy(l => l.Run.Event)
            .Select(e => new TelemetrySessionDto(
                e.Key,
                e.First().Run.EventStart,
                e.First().Run.Vehicle,
                e.GroupBy(l => l.Run.Number).Select(r => RunDto(laps, r.First().Run, r)).ToList()))
            .ToList();
        var ideals = laps.IdealLaps().Select(i => IdealDto(laps, i)).ToList();
        return ApiResponse.Json(
            new TrackLapsDto(track.Venue, track.Length, LapResampler.Step, laps.Boundaries, track.OfficialSplits is not null, sessions,
                ideals, a, b),
            ApiJson.Default);
    }

    private static ApiResponse Map(TrackLaps laps)
    {
        if (laps.Model is not { } model)
        {
            return ApiResponse.Error(404, $"No track model of {laps.Track.Venue}");
        }

        return ApiResponse.Json(
            new TrackMapDto(laps.Track.Venue, LapResampler.Step, model.Centre.X, model.Centre.Y,
                model.Source == CentreLineSource.Game ? "game" : "laps", model.HalfWidth, model.TrackSurfaces is not null,
                laps.Boundaries, laps.Track.SpeedTrapDistance),
            ApiJson.Default);
    }

    private static ApiResponse Lap(TrackLaps laps, string? id)
    {
        if (Resampled(laps, id) is not { } lap)
        {
            return ApiResponse.Error(404, $"No lap {id} on {laps.Track.Venue}");
        }

        // Off track goes with the lap's channels, so the interface never applies the rule itself
        return new ApiResponse(200, LapBinary.ContentType, LapBinary.Encode(id!, lap.Resampled, laps.Model?.OffTrack(lap.Resampled)));
    }

    private static ApiResponse CornersOf(TrackLaps laps, string? aId, string? bId)
    {
        if (Resampled(laps, aId) is not { } a)
        {
            return ApiResponse.Error(404, $"No lap {aId} on {laps.Track.Venue}");
        }

        var b = Resampled(laps, bId);
        var corners = Corners.Of(a.Resampled);
        List<CornerRideDto> Rides((ResampledLap Resampled, IReadOnlyList<Crash> Crashes) lap) =>
            corners.Select(c => RideDto(Corners.Ride(lap.Resampled, lap.Crashes, c))).ToList();
        return ApiResponse.Json(
            new CornersDto(corners.Select(c => new CornerDto(c.Min, c.Fast, c.From, c.To)).ToList(), Rides(a), b is null ? null : Rides(b.Value)),
            ApiJson.Default);
    }

    // Every crash on the track, in the order of the lap pickers
    private static ApiResponse CrashesOf(TrackLaps laps)
    {
        var track = laps.Track;
        var clean = laps.Laps.Where(l => !l.Lap.Crashed && !laps.Excluded(l)).Select(l => l.Resampled).ToList();
        var crashes = laps.Laps.SelectMany(l => l.Lap.Crashes.Select(c =>
        {
            var info = Crashes.Info(l.Run, l.Lap, c);
            var reference = Crashes.Clean(clean, track.Length, info);
            var flags = Crashes.Flags(info, reference);
            var p = info.Peaks;
            return new CrashDto(l.Id, l.Lap.Number, l.Run.Event, l.Run.Number, info.At, SectorAt(laps, info.At),
                new CrashValuesDto(info.Speed, info.Gear, info.Throttle, info.Lean, p.Lean, p.FrontBrake, p.FrontLock, p.RearSpin, p.RearAir),
                reference is null
                    ? null
                    : new CrashValuesDto(reference.Speed, reference.Gear, reference.Throttle, reference.Lean, reference.Peaks.Lean,
                        reference.Peaks.FrontBrake, reference.Peaks.FrontLock, reference.Peaks.RearSpin, reference.Peaks.RearAir),
                reference?.Laps ?? 0,
                new CrashFlagsDto(flags.Speed, flags.Gear, flags.Lean, flags.FrontBrake, flags.FrontLock, flags.RearSpin, flags.RearAir));
        })).ToList();
        return ApiResponse.Json(crashes, ApiJson.Default);
    }

    // The first sector whose end is at or after the distance; the last one past the line
    private static int SectorAt(TrackLaps laps, double metres)
    {
        var k = Enumerable.Range(1, laps.SectorCount).FirstOrDefault(k => metres <= laps.Boundaries[k] * laps.Track.Length);
        return k == 0 ? laps.SectorCount : k;
    }

    // A ridden lap, or an ideal lap stitched from its parts
    private static (ResampledLap Resampled, IReadOnlyList<Crash> Crashes)? Resampled(TrackLaps laps, string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        if (laps.Lap(id) is { } lap)
        {
            return (lap.Resampled, lap.Lap.Crashes);
        }

        return laps.Ideal(id) is { } ideal ? (TrackLaps.Stitch(ideal), []) : null;
    }

    private static TelemetryRunDto RunDto(TrackLaps laps, Run run, IEnumerable<RiddenLap> ridden)
    {
        var c = run.Conditions;
        return new TelemetryRunDto(
            run.Number,
            run.RunStart,
            new ConditionsDto(c.Session.ToString(), c.Weather.ToString(), c.AirTemperature, c.TrackTemperature, c.Setup?.Name,
                c.Setup?.Modified ?? false),
            ridden.Select(r =>
            {
                var l = r.Lap;
                return new TelemetryLapDto(
                    l.Id, l.Number, l.Time, l.Invalid, l.Crashed, l.CutShort, laps.Counts(r),
                    laps.SectorTimes(r).Select(t => double.IsFinite(t) ? t : (double?)null).ToList(),
                    laps.BadSectors(r), laps.AutoBadSectors(r), laps.ShortSectors(r), laps.SectorChoices(r), laps.Excluded(r),
                    laps.OffMetres(r), l.QuarterCoverage.DefaultIfEmpty(1).Min(),
                    Ecu(l.Ecu?.From), Ecu(l.Ecu?.To), l.SpeedTrap?.Kmh);
            }).ToList());
    }

    // An ideal lap's time in each of the track's sectors, read off the stitched lap
    private static IdealLapDto IdealDto(TrackLaps laps, IdealLap ideal)
    {
        double[] sectors;
        if (!ideal.Slices)
        {
            sectors = ideal.Parts.Select(p => p.Time).ToArray();
        }
        else
        {
            var time = TrackLaps.Stitch(ideal).Time;
            var n = time.Length;
            double At(double f) => f >= 1 ? ideal.Time : time[(int)Math.Round(f * (n - 1), MidpointRounding.AwayFromZero)];
            sectors = laps.Boundaries.Skip(1).Select((f, k) => At(f) - At(laps.Boundaries[k])).ToArray();
        }

        return new IdealLapDto(ideal.Id, ideal.Bike, ideal.Slices, ideal.Time, sectors);
    }

    private static CornerRideDto RideDto(CornerRide r) => new(r.BrakeOn < 0 ? null : r.BrakeOn, r.BrakeSpeed, r.PeakBrake, r.RearAir,
        r.MinSpeed, r.Gear, r.ExitSpeed, r.Time, r.Fell);

    private static EcuDto? Ecu(Core.Gpbstats.EcuSettings? e) => e is null ? null : new EcuDto(e.Map, e.Tc, e.Eb, e.Aw);

    private static ApiResponse Change<T>(byte[] body, JsonTypeInfo<T> type, Action<T> apply)
        where T : class
    {
        T? value;
        try
        {
            value = JsonSerializer.Deserialize(body, type);
        }
        catch (JsonException)
        {
            value = null;
        }

        if (value is null)
        {
            return ApiResponse.Error(400, $"Expected a {typeof(T).Name}");
        }

        apply(value);
        return ApiResponse.NoContent();
    }
}
