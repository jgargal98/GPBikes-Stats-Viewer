using GpbStats.Core.Gpbstats;

namespace GpbStats.Core.Sessions;

/// <summary>A timed lap of a run.</summary>
public sealed class Lap
{
    /// <summary>Unique id: the run name and the game's lap number, "...#r1#3".</summary>
    public required string Id { get; init; }

    /// <summary>The game's lap number.</summary>
    public required int Number { get; init; }

    /// <summary>Official lap time, seconds.</summary>
    public required double Time { get; init; }

    /// <summary>Start and end on the run's pinned clock; End - Start is the official time.</summary>
    public required double Start { get; init; }

    public required double End { get; init; }

    /// <summary>First telemetry sample at or after <see cref="Start"/>, and the same for <see cref="End"/>.</summary>
    public required int StartIndex { get; init; }

    public required int EndIndex { get; init; }

    public required bool Invalid { get; init; }

    /// <summary>Official cumulative split times from the lap start, and where each one was taken.</summary>
    public required IReadOnlyList<double> Splits { get; init; }

    public required IReadOnlyList<double> SplitDistances { get; init; }

    public required IReadOnlyList<Crash> Crashes { get; init; }

    public bool Crashed => Crashes.Count > 0;

    /// <summary>The rider's speed trap reading in this lap, if any.</summary>
    public required SpeedTrap? SpeedTrap { get; init; }

    /// <summary>ECU settings in force when the lap started and when it ended.</summary>
    public required (EcuSettings From, EcuSettings To)? Ecu { get; init; }

    /// <summary>
    /// Distance ridden in each quarter of the track, as a share of the quarter's length. Well
    /// under 1 means part of that quarter was skipped (the track was cut).
    /// </summary>
    public required IReadOnlyList<double> QuarterCoverage { get; init; }

    public IEnumerable<bool> ShortQuarters => QuarterCoverage.Select(c => c < LapRules.ShortQuarterCoverage);

    public bool CutShort => ShortQuarters.Any(s => s);
}

/// <summary>Where (track distance) and when (pinned clock) the game declared a crash.</summary>
public sealed record Crash(double Distance, double Time);

/// <summary>A speed trap reading and where on the track it was taken.</summary>
public sealed record SpeedTrap(double Kmh, double Distance);

/// <summary>Thresholds for judging laps.</summary>
public static class LapRules
{
    /// <summary>A quarter ridden for less than this share of its length counts as cut short.</summary>
    public const double ShortQuarterCoverage = 0.96;
}
