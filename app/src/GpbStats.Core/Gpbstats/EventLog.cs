using System.Text.Json;
using GpbStats.Core.Timing;

namespace GpbStats.Core.Gpbstats;

/// <summary>Header of a gpbstats event log: what was ridden, where, and by whom.</summary>
public sealed record EventHeader(string? At, string? Plugin, string? Rider, string? Bike, string? Track, double TrackLength);

/// <summary>One exit from the pits; the on-track clock starts again at each one.</summary>
public sealed record RunStart(int Number, string? At);

/// <summary>A timing event of a run, at on-track time T.</summary>
public abstract record TimingEvent(int Run, double T);

/// <summary>An official split: cumulative time from the lap start and where it was taken.</summary>
public sealed record SplitTime(int Run, double T, double? D, int TimeMs) : TimingEvent(Run, T);

/// <summary>A finish-line crossing; TimeMs is 0 for an untimed lap, such as the way out of the pits.</summary>
public sealed record LapCompleted(int Run, double T, int Lap, int TimeMs, bool Invalid) : TimingEvent(Run, T);

/// <summary>A speed trap reading of one rider.</summary>
public sealed record SpeedTrapReading(int Run, double T, double D, double Kmh, int RaceNum);

/// <summary>The moment the game declares a crash.</summary>
public sealed record CrashReported(int Run, double T, double D);

/// <summary>Engine map and rider aids, at the start of a run and on every change.</summary>
public sealed record EcuSettings(int Run, double T, double D, string? Map, int Tc, int Eb, int Aw);

/// <summary>A rider on the entry list.</summary>
public sealed record EntryListed(int RaceNum, string? Name);

/// <summary>
/// The JSON Lines log of one gpbstats event. Times ("t") are already corrected with
/// <see cref="GameClock"/>; lines that are not valid JSON are skipped.
/// </summary>
public sealed class EventLog
{
    public EventHeader? Header { get; private init; }
    public IReadOnlyList<RunStart> Runs { get; private init; } = [];

    /// <summary>Splits and finish-line crossings, in the order they happened.</summary>
    public IReadOnlyList<TimingEvent> Timing { get; private init; } = [];
    public IReadOnlyList<SpeedTrapReading> SpeedTraps { get; private init; } = [];
    public IReadOnlyList<CrashReported> Crashes { get; private init; } = [];
    public IReadOnlyList<EcuSettings> Ecu { get; private init; } = [];
    public IReadOnlyList<EntryListed> Entries { get; private init; } = [];

    public static EventLog Parse(string text)
    {
        EventHeader? header = null;
        List<RunStart> runs = [];
        List<TimingEvent> timing = [];
        List<SpeedTrapReading> traps = [];
        List<CrashReported> crashes = [];
        List<EcuSettings> ecu = [];
        List<EntryListed> entries = [];

        foreach (var line in text.Split('\n'))
        {
            if (!TryParseLine(line, out var json))
            {
                continue;
            }

            var e = new Fields(json);
            switch (e.String("type"))
            {
                case "event":
                    header ??= new EventHeader(e.String("at"), e.String("plugin"), e.String("rider"),
                        e.String("bike"), e.String("track"), e.Number("trackLength"));
                    break;
                case "run":
                    runs.Add(new RunStart(e.Int("run"), e.String("at")));
                    break;
                case "split":
                    timing.Add(new SplitTime(e.Int("run"), e.Time(), e.OptionalNumber("d"), e.Int("timeMs")));
                    break;
                case "lap":
                    timing.Add(new LapCompleted(e.Int("run"), e.Time(), e.Int("lap"), e.Int("timeMs"), e.Int("invalid") != 0));
                    break;
                case "speed":
                    traps.Add(new SpeedTrapReading(e.Int("run"), e.Time(), e.Number("d"), e.Number("kmh"), e.Int("raceNum")));
                    break;
                case "crash":
                    crashes.Add(new CrashReported(e.Int("run"), e.Time(), e.Number("d")));
                    break;
                case "ecu":
                    ecu.Add(new EcuSettings(e.Int("run"), e.Time(), e.Number("d"), e.String("map"),
                        e.Int("tc"), e.Int("eb"), e.Int("aw")));
                    break;
                case "entry":
                    entries.Add(new EntryListed(e.Int("raceNum"), e.String("name")));
                    break;
            }
        }

        return new EventLog
        {
            Header = header,
            Runs = runs,
            Timing = timing,
            SpeedTraps = traps,
            Crashes = crashes,
            Ecu = ecu,
            Entries = entries,
        };
    }

    private static bool TryParseLine(string line, out JsonElement json)
    {
        json = default;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(line);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            json = doc.RootElement.Clone();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Typed reads of one log line; missing or mistyped fields read as empty.</summary>
    private readonly struct Fields(JsonElement json)
    {
        public string? String(string name) =>
            json.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        public double? OptionalNumber(string name) =>
            json.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

        public double Number(string name) => OptionalNumber(name) ?? double.NaN;

        public int Int(string name) => (int)(OptionalNumber(name) ?? 0);

        public double Time() => GameClock.ToRealTime(Number("t"));
    }
}
