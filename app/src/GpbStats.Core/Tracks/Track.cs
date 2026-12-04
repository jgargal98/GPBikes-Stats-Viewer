using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;
using GpbStats.Core.Telemetry;

namespace GpbStats.Core.Tracks;

/// <summary>What the runs recorded on one track say about it: length and sector boundaries.</summary>
public sealed class Track
{
    /// <summary>Equal sectors used when the plugin recorded no split positions on the track.</summary>
    public const int FallbackSectors = 4;

    // A boundary just short of the line, so the last sector never has zero length
    private const double LastBoundaryLimit = 0.999;

    private Track(string venue, IReadOnlyList<Run> runs)
    {
        Venue = venue;
        Runs = runs;
        Length = MedianLapDistance(runs);
        OfficialSplits = MedianSplitDistances(runs.SelectMany(r => r.Laps));
        SectorBoundaries = OfficialSplits is { } splits
            ? [0, .. splits.Select(d => Math.Min(LastBoundaryLimit, d / Length)), 1]
            : Equal(FallbackSectors);
        var traps = runs.SelectMany(r => r.Laps).Where(l => l.SpeedTrap is not null).Select(l => l.SpeedTrap!.Distance).ToList();
        SpeedTrapDistance = traps.Count == 0 ? null : JsMath.UpperMedian(traps);
    }

    public string Venue { get; }

    public IReadOnlyList<Run> Runs { get; }

    /// <summary>Median of the furthest distance each lap reaches, metres.</summary>
    public double Length { get; }

    /// <summary>Where the game's splits are (median over the laps), or null if none was recorded.</summary>
    public IReadOnlyList<double>? OfficialSplits { get; }

    /// <summary>
    /// Sector boundaries as fractions of the lap: 0, ..., 1. The game's splits when recorded,
    /// otherwise <see cref="FallbackSectors"/> equal sectors.
    /// </summary>
    public IReadOnlyList<double> SectorBoundaries { get; }

    /// <summary>The game's sectors when recorded; otherwise this many equal ones.</summary>
    public IReadOnlyList<double> Boundaries(int equalSectors) =>
        OfficialSplits is not null || equalSectors == FallbackSectors
            ? SectorBoundaries
            : Equal(equalSectors);

    /// <summary>Boundaries of <paramref name="count"/> sectors of the same length.</summary>
    public static double[] Equal(int count) => Enumerable.Range(0, count + 1).Select(k => (double)k / count).ToArray();

    public int SectorCount => SectorBoundaries.Count - 1;

    /// <summary>Where the speed trap is (median of the readings), metres; null without readings.</summary>
    public double? SpeedTrapDistance { get; }

    public static Track Of(string venue, IEnumerable<Run> runs) => new(venue, runs.Where(r => r.Venue == venue).ToList());

    /// <summary>
    /// Time of each sector of a lap. Laps timed by the game use its own split times, to the
    /// millisecond; otherwise times come from the resampled lap, and a sector the rider
    /// skipped part of is NaN.
    /// </summary>
    public double[] SectorTimes(Run run, Lap lap) => SectorTimes(lap, SectorBoundaries, LapResampler.Resample(run, lap, Length));

    /// <summary>Time of each sector between the given boundaries, from the lap resampled on this track.</summary>
    public double[] SectorTimes(Lap lap, IReadOnlyList<double> boundaries, ResampledLap resampled)
    {
        var count = boundaries.Count - 1;
        if (OfficialSplits is not null && lap.Splits.Count == count - 1)
        {
            double[] cumulative = [0, .. lap.Splits, lap.Time];
            return cumulative.Skip(1).Select((t, k) => t - cumulative[k]).ToArray();
        }

        var times = new double[count];
        double previous = 0;
        for (var k = 1; k <= count; k++)
        {
            var end = k == count
                ? lap.Time
                : resampled.Time[Math.Min(resampled.Points - 1, (int)JsMath.Round(boundaries[k] * (resampled.Points - 1)))];
            double from = boundaries[k - 1] * Length, to = boundaries[k] * Length;
            var cut = resampled.Jumps.Any(j => j.From < to && j.To > from);
            times[k - 1] = cut ? double.NaN : end - previous;
            previous = end;
        }

        return times;
    }

    private static double MedianLapDistance(IEnumerable<Run> runs)
    {
        var furthest = runs.SelectMany(r => r.Laps.Select(l => Furthest(r.Telemetry[Columns.Distance], l))).ToList();
        return furthest.Count == 0 ? 0 : JsMath.UpperMedian(furthest);
    }

    private static double Furthest(double[] distance, Lap lap)
    {
        double max = 0;
        for (var i = lap.StartIndex; i < lap.EndIndex; i++)
        {
            max = Math.Max(max, distance[i]);
        }

        return max;
    }

    private static double[]? MedianSplitDistances(IEnumerable<Lap> laps)
    {
        var withSplits = laps.Where(l => l.SplitDistances.Count > 0).ToList();
        if (withSplits.Count == 0)
        {
            return null;
        }

        // Laps with every split recorded set the positions
        var count = withSplits.Max(l => l.SplitDistances.Count);
        var complete = withSplits.Where(l => l.SplitDistances.Count == count).ToList();
        return Enumerable.Range(0, count).Select(k => JsMath.UpperMedian(complete.Select(l => l.SplitDistances[k]))).ToArray();
    }
}
