using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;

namespace GpbStats.Core.Tracks;

/// <summary>A timed lap with its run and the lap resampled on the track's length.</summary>
public sealed record RiddenLap(Run Run, Lap Lap, ResampledLap Resampled)
{
    public string Id => Lap.Id;
}

/// <summary>
/// What the rider decided by hand: laps left out of bests and ideal laps, and sectors counted
/// or left out against the automatic verdict.
/// </summary>
/// <param name="Excluded">Ids of the laps left out.</param>
/// <param name="Sectors">By <see cref="SectorKey"/>: true leaves the sector out, false counts it.</param>
public sealed record LapChoices(IReadOnlySet<string> Excluded, IReadOnlyDictionary<string, bool> Sectors)
{
    public static readonly LapChoices None = new(new HashSet<string>(), new Dictionary<string, bool>());

    /// <summary>
    /// Key of a sector choice. The sector count is part of it, since equal-length sectors move
    /// when the count changes.
    /// </summary>
    public static string SectorKey(string lapId, int sectorCount, int sector) => $"{lapId}|{sectorCount}|{sector}";
}

/// <summary>A stretch of an ideal lap and the lap it comes from.</summary>
public sealed record IdealPart(RiddenLap Lap, double Time);

/// <summary>
/// The best a bike has done on a track, stitched from its laps: the best time of each sector,
/// or of each ~100 m slice, which shows the real potential.
/// </summary>
/// <param name="Slices">Built from ~100 m slices rather than the sectors.</param>
/// <param name="Boundaries">Where its parts start and end, as fractions of the lap.</param>
public sealed record IdealLap(string Id, string Bike, bool Slices, IReadOnlyList<double> Boundaries, IReadOnlyList<IdealPart> Parts)
{
    public const string Prefix = "ideal|";
    public const string SlicesPrefix = "ideal100|";

    public double Time => Parts.Sum(p => p.Time);
}

/// <summary>
/// The laps of a track judged with the rider's choices and a sector split: which sectors
/// can set a best, which laps count, and the ideal laps.
/// </summary>
public sealed class TrackLaps
{
    /// <summary>Length of the slices of the second ideal lap, metres.</summary>
    public const double SliceLength = 100;

    private readonly Dictionary<string, bool[]?> _offTrack = [];
    private IReadOnlyList<IdealLap>? _ideals;

    /// <param name="laps">In the order of the lap pickers: newest session first, then runs and laps as ridden.</param>
    /// <param name="boundaries">Sector boundaries, from <see cref="Tracks.Track.Boundaries"/>.</param>
    public TrackLaps(Track track, IReadOnlyList<RiddenLap> laps, TrackModel? model, LapChoices choices, IReadOnlyList<double> boundaries)
    {
        Track = track;
        Laps = laps;
        Model = model;
        Choices = choices;
        Boundaries = boundaries;
    }

    public Track Track { get; }

    public IReadOnlyList<RiddenLap> Laps { get; }

    public TrackModel? Model { get; }

    public LapChoices Choices { get; }

    public IReadOnlyList<double> Boundaries { get; }

    public int SectorCount => Boundaries.Count - 1;

    public RiddenLap? Lap(string id) => Laps.FirstOrDefault(l => l.Id == id);

    public bool Excluded(RiddenLap lap) => Choices.Excluded.Contains(lap.Id);

    /// <summary>Per point, whether the lap was off track; null without surface data.</summary>
    public bool[]? OffTrack(RiddenLap lap)
    {
        if (!_offTrack.TryGetValue(lap.Id, out var off))
        {
            off = Model?.OffTrack(lap.Resampled);
            _offTrack[lap.Id] = off;
        }

        return off;
    }

    /// <summary>Distance the lap spent off track, metres.</summary>
    public double OffMetres(RiddenLap lap) => (OffTrack(lap)?.Count(o => o) ?? 0) * LapResampler.Step;

    public double[] SectorTimes(RiddenLap lap) => Track.SectorTimes(lap.Lap, Boundaries, lap.Resampled);

    /// <summary>Sectors where part of the track was cut.</summary>
    public bool[] ShortSectors(RiddenLap lap) => TrackModel.BadSectors(lap.Lap, null, Boundaries);

    /// <summary>The automatic verdict: cut, or both tyres off track for more than a few metres.</summary>
    public bool[] AutoBadSectors(RiddenLap lap) => TrackModel.BadSectors(lap.Lap, OffTrack(lap), Boundaries);

    /// <summary>The rider's choice for each sector: true left out, false counted, null automatic.</summary>
    public bool?[] SectorChoices(RiddenLap lap) => Enumerable.Range(0, SectorCount)
        .Select(k => Choices.Sectors.TryGetValue(LapChoices.SectorKey(lap.Id, SectorCount, k), out var o) ? o : (bool?)null)
        .ToArray();

    /// <summary>
    /// Sectors whose time cannot set a best: the whole lap is excluded, or the automatic
    /// verdict unless the rider overrode it for that sector.
    /// </summary>
    public bool[] BadSectors(RiddenLap lap)
    {
        var excluded = Excluded(lap);
        var choices = SectorChoices(lap);
        return AutoBadSectors(lap).Select((auto, k) => excluded || (choices[k] ?? auto)).ToArray();
    }

    /// <summary>
    /// Whether the lap can be the best lap: as in MotoGP practice, every sector must count,
    /// so leaving the track cancels it unless the rider decided that stretch was not off. A
    /// lap the game declared invalid, or with a sector the rider skipped, cannot either.
    /// </summary>
    public bool Counts(RiddenLap lap) =>
        !Excluded(lap) && !lap.Lap.Invalid && !BadSectors(lap).Any(b => b) && SectorTimes(lap).All(double.IsFinite);

    /// <summary>Ideal laps of each bike: from its best sectors and from its best ~100 m slices.</summary>
    public IReadOnlyList<IdealLap> IdealLaps() => _ideals ??= BuildIdealLaps();

    /// <summary>An ideal lap of this track by id, or null.</summary>
    public IdealLap? Ideal(string id) => IdealLaps().FirstOrDefault(l => l.Id == id);

    /// <summary>
    /// An ideal lap as one lap: each part taken from its lap, its clock carried on from the
    /// previous part. Only channels every part has are kept.
    /// </summary>
    public static ResampledLap Stitch(IdealLap ideal)
    {
        var parts = ideal.Parts.Select(p => p.Lap.Resampled).ToList();
        var n = parts[0].Points;
        var keys = parts[0].Channels.Keys.Where(k => parts.All(p => p.Channels.ContainsKey(k))).ToList();
        var time = new double[n];
        var channels = keys.ToDictionary(k => k, _ => new double[n]);

        double offset = 0;
        var count = ideal.Parts.Count;
        for (var k = 0; k < count; k++)
        {
            var from = (int)JsMath.Round(ideal.Boundaries[k] * (n - 1));
            var to = k == count - 1 ? n - 1 : (int)JsMath.Round(ideal.Boundaries[k + 1] * (n - 1));
            var part = parts[k];
            for (var g = from; g <= to; g++)
            {
                time[g] = offset + part.Time[g] - part.Time[from];
                foreach (var key in keys)
                {
                    channels[key][g] = part.Channels[key][g];
                }
            }

            offset += ideal.Parts[k].Time;
        }

        return new ResampledLap { TrackLength = parts[0].TrackLength, Time = time, Channels = channels, Jumps = [] };
    }

    private List<IdealLap> BuildIdealLaps()
    {
        List<IdealLap> ideals = [];
        foreach (var bike in Laps.GroupBy(l => l.Run.Vehicle))
        {
            var laps = bike.ToList();
            var sectors = Best(laps.Select(l => (l, SectorTimes(l), BadSectors(l))).ToList(), SectorCount);
            // A sector with no clean time leaves no ideal lap
            if (sectors is not null)
            {
                ideals.Add(new IdealLap(IdealLap.Prefix + Track.Venue + "|" + bike.Key, bike.Key, false, Boundaries, sectors));
            }

            // A slice counts unless its lap is excluded, the rider left its sector out (or in),
            // or it was cut or ridden off track
            var slices = Math.Max(SectorCount, (int)JsMath.Round(Track.Length / SliceLength));
            var sliceBoundaries = Tracks.Track.Equal(slices);
            var sliceTimes = laps.Select(l =>
            {
                var auto = TrackModel.BadSectors(l.Lap, OffTrack(l), sliceBoundaries);
                var choices = SectorChoices(l);
                var excluded = Excluded(l);
                var bad = auto.Select((a, j) =>
                {
                    var middle = (sliceBoundaries[j] + sliceBoundaries[j + 1]) / 2;
                    var k = Math.Max(0, Enumerable.Range(0, SectorCount).FirstOrDefault(i => middle >= Boundaries[i] && middle < Boundaries[i + 1], -1));
                    return excluded || (choices[k] ?? a);
                }).ToArray();
                return (l, Track.SectorTimes(l.Lap, sliceBoundaries, l.Resampled), bad);
            }).ToList();
            var best = Best(sliceTimes, slices);
            if (best is not null)
            {
                ideals.Add(new IdealLap(IdealLap.SlicesPrefix + Track.Venue + "|" + bike.Key, bike.Key, true, sliceBoundaries, best));
            }
        }

        return ideals;
    }

    // The fastest clean time of each part; the first lap wins a tie. Null if a part has none.
    private static List<IdealPart>? Best(List<(RiddenLap Lap, double[] Times, bool[] Bad)> laps, int parts)
    {
        List<IdealPart> best = [];
        for (var k = 0; k < parts; k++)
        {
            IdealPart? b = null;
            foreach (var (lap, times, bad) in laps)
            {
                if (!bad[k] && !double.IsNaN(times[k]) && (b is null || times[k] < b.Time))
                {
                    b = new IdealPart(lap, times[k]);
                }
            }

            if (b is null)
            {
                return null;
            }

            best.Add(b);
        }

        return best;
    }
}
