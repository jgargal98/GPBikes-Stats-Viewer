using System.Text.Json;
using GpbStats.Core.Timing;

namespace GpbStats.Core.Gpbstats;

/// <summary>Header of a gpbstats event log: what was ridden, where, and by whom.</summary>
/// <param name="EventType">1 testing, 2 race.</param>
public sealed record EventHeader(string? At, string? Plugin, string? Rider, string? Bike, string? Track, double TrackLength, int? EventType);

/// <summary>One exit from the pits; the on-track clock starts again at each one.</summary>
/// <param name="Session">Session code, read with the event type (<see cref="Sessions.RunConditions"/>).</param>
/// <param name="Conditions">0 sunny, 1 cloudy, 2 rainy.</param>
/// <param name="Setup">Setup file name as the game reports it.</param>
public sealed record RunStart(int Number, string? At, int Session, int Conditions, double AirTemperature,
    double TrackTemperature, string? Setup);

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

/// <summary>A piece of the game's track centre line: a straight (type 0) or an arc.</summary>
/// <param name="Radius">Signed; the game documents negative as a left turn.</param>
/// <param name="Angle">Heading at the start, degrees, the game's "0 = north".</param>
/// <param name="X">Start position, metres.</param>
public sealed record TrackSegment(int Type, double Length, double Radius, double Angle, double X, double Y);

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

    /// <summary>The game's track centre line, or empty if the log has none.</summary>
    public IReadOnlyList<TrackSegment> Segments { get; private init; } = [];

    public static EventLog Parse(string text)
    {
        EventHeader? header = null;
        List<RunStart> runs = [];
        List<TimingEvent> timing = [];
        List<SpeedTrapReading> traps = [];
        List<CrashReported> crashes = [];
        List<EcuSettings> ecu = [];
        List<EntryListed> entries = [];
        List<TrackSegment>? segments = null;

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
                        e.String("bike"), e.String("track"), e.Number("trackLength"), e.OptionalInt("eventType"));
                    break;
                case "run":
                    runs.Add(new RunStart(e.Int("run"), e.String("at"), e.Int("session"), e.Int("conditions"),
                        e.Number("airTemp"), e.Number("trackTemp"), e.String("setup")));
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
                case "track":
                    segments ??= e.Segments();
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
            Segments = segments ?? [],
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

        public int Int(string name) => OptionalInt(name) ?? 0;

        public int? OptionalInt(string name) => (int?)OptionalNumber(name);

        public double Time() => GameClock.ToRealTime(Number("t"));

        // Each segment is [type, length, radius, angle, x, y, z]; malformed ones are skipped
        public List<TrackSegment> Segments()
        {
            List<TrackSegment> segments = [];
            if (!json.TryGetProperty("segments", out var list) || list.ValueKind != JsonValueKind.Array)
            {
                return segments;
            }

            foreach (var s in list.EnumerateArray())
            {
                if (s.ValueKind == JsonValueKind.Array && s.GetArrayLength() >= 6 &&
                    s.EnumerateArray().Take(6).All(v => v.ValueKind == JsonValueKind.Number))
                {
                    segments.Add(new TrackSegment((int)s[0].GetDouble(), s[1].GetDouble(), s[2].GetDouble(),
                        s[3].GetDouble(), s[4].GetDouble(), s[5].GetDouble()));
                }
            }

            return segments;
        }
    }
}
