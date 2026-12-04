using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;
using GpbStats.Core.Timing;

namespace GpbStats.Core.Tracks;

/// <summary>Where the centre line of a <see cref="TrackModel"/> comes from.</summary>
public enum CentreLineSource
{
    /// <summary>The game's own layout, recorded by the plugin.</summary>
    Game,

    /// <summary>The average line of the fastest clean laps, an approximation.</summary>
    Laps,
}

/// <summary>
/// The track as the laps ridden on it show it: centre line, half width, and which surfaces
/// count as track. Off track follows MotoGP's rule: both tyres outside the track and kerbs.
/// </summary>
public sealed class TrackModel
{
    /// <summary>Laps the model is built from: the fastest ones without a cut or a crash.</summary>
    public const int ReferenceLaps = 5;

    /// <summary>A sector with at least this many off-track points (2 m each) cannot set a best.</summary>
    public const int OffPointsForBadSector = 3;

    // The game's line is used only if it lies where the laps were ridden
    private const double MaxGameLineDistance = 20;

    private const int SmoothingPoints = 5;
    private const double WidthPercentile = 0.97;
    private const double MinHalfWidth = 4, MaxHalfWidth = 10, DefaultHalfWidth = 6;

    // A second kind of kerb: ridden at least this share of the time, at most this much
    // further from the centre line than the main kerbs
    private const double SecondKerbShare = 0.0025, SecondKerbMargin = 0.5;

    private TrackModel(CentreLine centre, CentreLineSource source, double halfWidth, IReadOnlySet<int>? surfaces)
    {
        Centre = centre;
        Source = source;
        HalfWidth = halfWidth;
        TrackSurfaces = surfaces;
    }

    public CentreLine Centre { get; }

    public CentreLineSource Source { get; }

    /// <summary>Half the track's width, metres (estimated).</summary>
    public double HalfWidth { get; }

    /// <summary>Surface codes of the track and its kerbs; null when the laps carry no surface data.</summary>
    public IReadOnlySet<int>? TrackSurfaces { get; }

    /// <summary>The model of a track, or null if it has no clean lap to build it from.</summary>
    public static TrackModel? Build(IEnumerable<(Run Run, Lap Lap, ResampledLap Resampled)> laps)
    {
        var reference = laps.Where(l => !l.Lap.CutShort && !l.Lap.Crashed)
            .OrderBy(l => l.Lap.Time)
            .Take(ReferenceLaps)
            .Select(l => l.Resampled)
            .ToList();
        if (reference.Count == 0)
        {
            return null;
        }

        var n = reference[0].Points;
        var centre = new CentreLine(
            Smooth(Average(reference, "x", n)),
            Smooth(Average(reference, "y", n)));
        var source = CentreLineSource.Laps;

        var segments = GameSegments(laps);
        if (segments.Count > 0)
        {
            var game = CentreLine.FromSegments(segments).AlignedTo(centre, n);
            if (game.MeanDistanceTo(centre) < MaxGameLineDistance)
            {
                (centre, source) = (game, CentreLineSource.Game);
            }
        }

        var surfaces = Surfaces(reference, centre);
        return new TrackModel(centre, source, MeasureHalfWidth(reference, centre, surfaces?.Main), surfaces?.Track);
    }

    /// <summary>Per point of a lap, whether it was off track; null without surface data.</summary>
    public bool[]? OffTrack(ResampledLap lap)
    {
        if (TrackSurfaces is null || !lap.Channels.TryGetValue("matr", out var rear) || !lap.Channels.TryGetValue("matf", out var front))
        {
            return null;
        }

        // A wheel in the air (0) is neither in nor out: a wheelie on the grass still counts,
        // and one wheel on the kerb keeps the bike on track
        bool On(double m) => TrackSurfaces.Contains((int)m);
        return rear.Select((r, i) => !On(r) && !On(front[i]) && (r != 0 || front[i] != 0)).ToArray();
    }

    /// <summary>Distance the lap spent off track, metres.</summary>
    public double OffMetres(ResampledLap lap) => (OffTrack(lap)?.Count(o => o) ?? 0) * LapResampler.Step;

    /// <summary>
    /// Sectors whose time cannot set a best: part of the track was cut, or both tyres went
    /// off track for more than a few metres.
    /// </summary>
    /// <param name="off">The lap's <see cref="OffTrack"/>; null when unknown.</param>
    public static bool[] BadSectors(Lap lap, bool[]? off, IReadOnlyList<double> boundaries)
    {
        var shortQuarters = lap.ShortQuarters.ToList();
        return Enumerable.Range(0, boundaries.Count - 1).Select(k =>
        {
            var (from, to) = (boundaries[k], boundaries[k + 1]);
            if (shortQuarters.Where((s, q) => s && q / 4.0 < to && (q + 1) / 4.0 > from).Any())
            {
                return true;
            }

            if (off is null)
            {
                return false;
            }

            var last = off.Length - 1;
            var count = 0;
            for (var i = (int)JsMath.Round(from * last); i < (int)JsMath.Round(to * last); i++)
            {
                count += off[i] ? 1 : 0;
            }

            return count >= OffPointsForBadSector;
        }).ToArray();
    }

    private static List<Gpbstats.TrackSegment> GameSegments(IEnumerable<(Run Run, Lap Lap, ResampledLap Resampled)> laps) =>
        laps.Select(l => l.Run.Segments).FirstOrDefault(s => s.Count > 0)?.ToList() ?? [];

    private static double[] Average(List<ResampledLap> laps, string channel, int n) =>
        Enumerable.Range(0, n).Select(i => laps.Sum(l => l.Channels[channel][i]) / laps.Count).ToArray();

    // Moving average over about 20 m
    private static double[] Smooth(double[] v) => v.Select((_, i) =>
    {
        int from = Math.Max(0, i - SmoothingPoints), to = Math.Min(v.Length - 1, i + SmoothingPoints);
        double sum = 0;
        for (var j = from; j <= to; j++)
        {
            sum += v[j];
        }

        return sum / (to - from + 1);
    }).ToArray();

    // The most ridden surface is the track and the next one its kerbs. Some tracks have a
    // second kind of kerb (Monza's surface 7, Motegi's 9): any other surface ridden regularly
    // (a share of the points) no further from the centre line than the kerbs is one too. Grass
    // and painted run-off lie further out, or are ridden only now and then. 0 is a wheel in the air.
    private static (int Main, IReadOnlySet<int> Track)? Surfaces(List<ResampledLap> laps, CentreLine centre)
    {
        var points = laps.Where(l => l.Channels.ContainsKey("matr") && l.Channels.ContainsKey("matf"))
            .SelectMany(l => Enumerable.Range(1, centre.Points - 2).Select(i => (Lap: l, I: i)))
            .ToList();
        var ridden = points.Select(p => (int)p.Lap.Channels["matr"][p.I]).Where(m => m != 0).ToList();
        var order = ridden.GroupBy(m => m)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .Select(g => (Surface: g.Key, Share: (double)g.Count() / ridden.Count))
            .ToList();
        if (order.Count == 0)
        {
            return null;
        }

        HashSet<int> track = [.. order.Take(2).Select(o => o.Surface)];
        if (order.Count > 2)
        {
            // Distance from the centre line of the points where both wheels are on a surface
            var distances = points
                .Where(p => p.Lap.Channels["matr"][p.I] == p.Lap.Channels["matf"][p.I])
                .GroupBy(p => (int)p.Lap.Channels["matr"][p.I])
                .ToDictionary(g => g.Key, g => Median(g.Select(p => Lateral(centre, p.Lap, p.I))));
            var kerb = distances.GetValueOrDefault(order[1].Surface, double.NaN);
            track.UnionWith(order.Skip(2)
                .Where(o => o.Share >= SecondKerbShare && distances.TryGetValue(o.Surface, out var d) && d <= kerb + SecondKerbMargin)
                .Select(o => o.Surface));
        }

        return (order[0].Surface, track);
    }

    // Distance of a lap's point from the centre line, metres
    private static double Lateral(CentreLine c, ResampledLap lap, int i)
    {
        double tx = c.X[i + 1] - c.X[i - 1], ty = c.Y[i + 1] - c.Y[i - 1];
        var length = Math.Sqrt((tx * tx) + (ty * ty)) is var l && l != 0 ? l : 1;
        return Math.Abs((((lap.Channels["x"][i] - c.X[i]) * -ty) + ((lap.Channels["y"][i] - c.Y[i]) * tx)) / length);
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }

    // How far from the centre line the laps go while both wheels are on the main surface
    private static double MeasureHalfWidth(List<ResampledLap> laps, CentreLine c, int? main)
    {
        List<double> offsets = [];
        foreach (var lap in laps)
        {
            lap.Channels.TryGetValue("matr", out var rear);
            lap.Channels.TryGetValue("matf", out var front);
            for (var i = 1; i < c.Points - 1; i++)
            {
                if (main is { } m && (rear?[i] != m || front?[i] != m))
                {
                    continue;
                }

                offsets.Add(Lateral(c, lap, i));
            }
        }

        if (offsets.Count == 0)
        {
            return DefaultHalfWidth;
        }

        offsets.Sort();
        return Math.Max(MinHalfWidth, Math.Min(MaxHalfWidth, offsets[(int)Math.Floor(offsets.Count * WidthPercentile)]));
    }
}
