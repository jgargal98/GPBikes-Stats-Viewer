using GpbStats.Core.Sessions;
using GpbStats.Core.Telemetry;
using GpbStats.Core.Timing;

namespace GpbStats.Core.Gpbstats;

/// <summary>Builds one <see cref="Run"/> from its samples and the event log.</summary>
internal static class RunBuilder
{
    private sealed record TimedLap(LapCompleted Event, ClockPoint Start, ClockPoint End, IReadOnlyList<SplitTime> Splits);

    public static Run Build(string eventName, EventLog log, EventHeader header, RunStart start,
        IReadOnlyList<string> columns, IReadOnlyList<double[]> samples)
    {
        var telemetry = ToTable(columns, samples);
        var recorded = telemetry[Columns.Time];
        var crossings = new FinishLine(recorded, telemetry[Columns.Distance], header.TrackLength);

        var (anchors, timedLaps) = PinToOfficialTiming(log.Timing.Where(e => e.Run == start.Number), crossings);
        var clock = new RunClock(anchors);
        var time = Array.ConvertAll(recorded, clock.ToTrue);
        telemetry = telemetry.With(Columns.RawTime, recorded).With(Columns.Time, time);

        var name = $"{eventName}#r{start.Number}";
        var runMaxDistance = Math.Max(0, telemetry[Columns.Distance].Max());
        var laps = timedLaps.Select(l => BuildLap(name, l, log, header, start.Number, clock, telemetry, runMaxDistance)).ToList();

        return new Run
        {
            Name = name,
            Event = eventName,
            Number = start.Number,
            Venue = WithoutQuotes(header.Track),
            Vehicle = WithoutQuotes(header.Bike),
            EventStart = header.At ?? start.At,
            RunStart = start.At,
            Conditions = RunConditions.FromCodes(header.EventType, start.Session, start.Conditions,
                start.AirTemperature, start.TrackTemperature, start.Setup),
            SampleRate = (int)JsMath.Round((recorded.Length - 1) / Math.Max(1e-6, recorded[^1] - recorded[0])),
            Telemetry = telemetry,
            Laps = laps,
        };
    }

    private static TelemetryTable ToTable(IReadOnlyList<string> columns, IReadOnlyList<double[]> samples)
    {
        var table = new Dictionary<string, double[]>();
        for (var c = 0; c < columns.Count; c++)
        {
            var k = c;
            var values = samples.Select(r => r[k]).ToArray();
            table[columns[c]] = columns[c] == Columns.Time ? Array.ConvertAll(values, GameClock.ToRealTime) : values;
        }

        return new TelemetryTable(table);
    }

    /// <summary>
    /// Anchors (recorded time to true time) from the official timing of each timed lap, and the
    /// timed laps with their start and end on both clocks.
    /// </summary>
    private static (List<ClockPoint> Anchors, List<TimedLap> Laps) PinToOfficialTiming(
        IEnumerable<TimingEvent> timing, FinishLine crossings)
    {
        List<ClockPoint> anchors = [];
        List<TimedLap> laps = [];
        List<SplitTime> splits = [];
        ClockPoint? previousEnd = null; // the latest finish-line crossing, on both clocks

        foreach (var e in timing)
        {
            if (e is SplitTime split)
            {
                splits.Add(split);
                continue;
            }

            var lap = (LapCompleted)e;
            var endRecorded = crossings.Nearest(lap.T);
            if (lap.TimeMs > 0)
            {
                var duration = lap.TimeMs / 1000.0;
                // First timed lap of the run: it started at the crossing one lap earlier
                var lapStart = previousEnd ?? Unpinned(crossings.Nearest(endRecorded - duration));
                var inLap = splits.Where(s => s.T > lapStart.Recorded && s.T < endRecorded).ToList();
                var lapEnd = new ClockPoint(endRecorded, lapStart.True + duration);

                anchors.Add(lapStart);
                anchors.AddRange(inLap.Select(s => new ClockPoint(s.T, lapStart.True + (s.TimeMs / 1000.0))));
                anchors.Add(lapEnd);
                laps.Add(new TimedLap(lap, lapStart, lapEnd, inLap.Where(s => s.D is not null).ToList()));
                previousEnd = lapEnd;
            }
            else
            {
                // Untimed lap (out of the pits): the clock carries on as it is from the last anchor
                var last = anchors.Count > 0 ? anchors[^1] : Unpinned(endRecorded);
                previousEnd = new ClockPoint(endRecorded, last.True + (endRecorded - last.Recorded));
            }

            splits = [];
        }

        return (anchors, laps);
    }

    private static ClockPoint Unpinned(double recorded) => new(recorded, recorded);

    private static Lap BuildLap(string runName, TimedLap timed, EventLog log, EventHeader header, int run,
        RunClock clock, TelemetryTable telemetry, double runMaxDistance)
    {
        var time = telemetry[Columns.Time];
        int startIndex = FirstAtOrAfter(time, timed.Start.True), endIndex = FirstAtOrAfter(time, timed.End.True);
        bool InLap(double t) => t > timed.Start.Recorded && t <= timed.End.Recorded;

        // Speed trap readings are the player's own (matched by name), or all if no entry list
        var mine = log.Entries.Where(e => e.Name == header.Rider).Select(e => e.RaceNum).ToHashSet();
        var trap = log.SpeedTraps.FirstOrDefault(e => e.Run == run && (mine.Count == 0 || mine.Contains(e.RaceNum)) && InLap(e.T));

        var ecu = log.Ecu.Where(e => e.Run == run).ToList();
        EcuSettings InForceAt(double t) => ecu.LastOrDefault(e => e.T <= t) ?? ecu[0];

        return new Lap
        {
            Id = $"{runName}#{timed.Event.Lap}",
            Number = timed.Event.Lap,
            Time = timed.Event.TimeMs / 1000.0,
            Start = timed.Start.True,
            End = timed.End.True,
            StartIndex = startIndex,
            EndIndex = endIndex,
            Invalid = timed.Event.Invalid,
            Splits = timed.Splits.Select(s => s.TimeMs / 1000.0).ToList(),
            SplitDistances = timed.Splits.Select(s => s.D!.Value).ToList(),
            Crashes = log.Crashes.Where(c => c.Run == run && InLap(c.T)).Select(c => new Crash(c.D, clock.ToTrue(c.T))).ToList(),
            SpeedTrap = trap is null ? null : new SpeedTrap(trap.Kmh, trap.D),
            Ecu = ecu.Count > 0 ? (InForceAt(timed.Start.Recorded), InForceAt(timed.End.Recorded)) : null,
            QuarterCoverage = QuarterCoverage.Of(telemetry, startIndex, endIndex, runMaxDistance),
        };
    }

    /// <summary>Index of the first value not below <paramref name="target"/> in an ascending array.</summary>
    internal static int FirstAtOrAfter(double[] sorted, double target)
    {
        int low = 0, high = sorted.Length - 1;
        while (low < high)
        {
            var mid = (low + high) >> 1;
            if (sorted[mid] < target)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low;
    }

    // Names as the built-in plugin's CSV reader left them, so both group together
    private static string WithoutQuotes(string? name) => (string.IsNullOrEmpty(name) ? "?" : name).Replace("\"", "", StringComparison.Ordinal);
}
