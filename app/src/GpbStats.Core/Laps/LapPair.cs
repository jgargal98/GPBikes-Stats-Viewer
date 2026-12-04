using GpbStats.Core.Sessions;

namespace GpbStats.Core.Laps;

/// <summary>A lap with the run it belongs to.</summary>
public sealed record RunLap(Run Run, Lap Lap);

/// <summary>The two laps the telemetry opens with on a track.</summary>
public static class LapPair
{
    /// <summary>
    /// A: the fastest lap that counts (timed by the game as valid, not cut short, every sector
    /// timed), or the fastest lap if none counts. B: the fastest other lap on a different bike,
    /// or the next fastest.
    /// </summary>
    public static (string? A, string? B) Default(IReadOnlyList<RunLap> laps, Func<RunLap, bool> counts)
    {
        var ordered = laps.OrderBy(l => counts(l) ? 0 : 1).ThenBy(l => l.Lap.Time).ToList();
        if (ordered.Count == 0)
        {
            return (null, null);
        }

        var a = ordered[0];
        var others = ordered.Skip(1).ToList();
        var b = others.FirstOrDefault(l => l.Run.Vehicle != a.Run.Vehicle) ?? others.FirstOrDefault();
        return (a.Lap.Id, b?.Lap.Id);
    }
}
