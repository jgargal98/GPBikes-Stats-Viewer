using System.Text.Json;
using GpbStats.Core.Gpbstats;
using GpbStats.Core.Laps;
using GpbStats.Core.Records;
using GpbStats.Core.Sessions;
using GpbStats.Core.Tracks;

namespace GpbStats.Core.Tests.Reference;

/// <summary>
/// The core must give the same results as the web viewer it replaces, for the real sessions
/// in reference/fixtures (reference/README.md).
/// </summary>
[Collection(ReferenceGroup.Name)]
public sealed class ReferenceTests(ReferenceData data)
{
    // Times are doubles from the same arithmetic: they may differ only in the last bits
    private const double Tolerance = 1e-6;

    [Fact]
    public void Records_match()
    {
        var expected = data.Expected("records.json").EnumerateArray().ToList();
        var actual = RecordsIni.Parse(data.RecordsIniText);

        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < actual.Count; i++)
        {
            var e = expected[i];
            Assert.Equal(e[0].GetString(), actual[i].Track);
            Assert.Equal(e[1].GetString(), actual[i].Bike);
            Assert.Equal(e[2].GetDouble(), actual[i].Time);
            Assert.Equal(e[3].GetInt64(), actual[i].SetAt);
        }
    }

    [Fact]
    public void Runs_match()
    {
        var expected = data.Expected("sessions.json").EnumerateArray().ToList();

        Assert.Equal(expected.Select(e => e.GetProperty("name").GetString()), data.Runs.Select(r => r.Name));
        for (var i = 0; i < data.Runs.Count; i++)
        {
            AssertRun(expected[i], data.Runs[i]);
        }
    }

    [Fact]
    public void Tracks_match()
    {
        foreach (var e in data.Expected("venues.json").EnumerateArray())
        {
            var track = Track.Of(e.GetProperty("venue").GetString()!, data.Runs);
            var context = track.Venue;

            Close(e.GetProperty("length").GetDouble(), track.Length, context);
            AssertNumbers(e.GetProperty("sectorFr"), track.SectorBoundaries, context);
            if (e.GetProperty("officialSplits").ValueKind == JsonValueKind.Null)
            {
                Assert.Null(track.OfficialSplits);
            }
            else
            {
                AssertNumbers(e.GetProperty("officialSplits"), track.OfficialSplits!, context);
            }

            foreach (var lapJson in e.GetProperty("laps").EnumerateArray())
            {
                var (run, lap) = FindLap(lapJson.GetProperty("id").GetString()!);
                AssertNumbers(lapJson.GetProperty("sectorTimes"), track.SectorTimes(run, lap), lap.Id);
            }
        }
    }

    [Fact]
    public void Sectors_that_cannot_set_a_best_match()
    {
        foreach (var e in data.Expected("venues.json").EnumerateArray())
        {
            var track = Track.Of(e.GetProperty("venue").GetString()!, data.Runs);
            var laps = track.Runs.SelectMany(r => r.Laps.Select(l => (r, l, LapResampler.Resample(r, l, track.Length)))).ToList();
            var model = TrackModel.Build(laps);

            foreach (var lapJson in e.GetProperty("laps").EnumerateArray())
            {
                var (run, lap, resampled) = laps.Single(l => l.l.Id == lapJson.GetProperty("id").GetString());
                var bad = TrackModel.BadSectors(lap, model?.OffTrack(resampled), track.SectorBoundaries);
                Assert.True(
                    lapJson.GetProperty("badSectors").EnumerateArray().Select(b => b.GetBoolean()).SequenceEqual(bad),
                    $"{lap.Id}: {string.Join(',', bad)} off {model?.OffTrack(resampled)?.Count(o => o) * LapResampler.Step} m");
                Assert.Equal(lapJson.GetProperty("counts").GetBoolean(), !bad.Any(b => b));
            }
        }
    }

    [Fact]
    public void Resampled_laps_match()
    {
        foreach (var e in data.Expected("resampled.json.gz").EnumerateArray())
        {
            var track = Track.Of(e.GetProperty("venue").GetString()!, data.Runs);
            Assert.Equal(LapResampler.Step, e.GetProperty("step").GetDouble());

            foreach (var lapJson in e.GetProperty("laps").EnumerateObject())
            {
                var (run, lap) = FindLap(lapJson.Name);
                var resampled = LapResampler.Resample(run, lap, track.Length);

                // The reference keeps time to 0.1 ms and speed to 0.01 km/h
                AssertRounded(lapJson.Value.GetProperty("t"), resampled.Time, 4, lap.Id + " time");
                AssertRounded(lapJson.Value.GetProperty("speed"), resampled.Channels["speed"], 2, lap.Id + " speed");

                var jumps = lapJson.Value.GetProperty("jumps").EnumerateArray().ToList();
                Assert.Equal(jumps.Count, resampled.Jumps.Count);
                for (var k = 0; k < jumps.Count; k++)
                {
                    Close(jumps[k][0].GetDouble(), resampled.Jumps[k].From, lap.Id);
                    Close(jumps[k][1].GetDouble(), resampled.Jumps[k].To, lap.Id);
                }
            }
        }
    }

    private static void AssertRun(JsonElement e, Run run)
    {
        var context = run.Name;
        Assert.Equal(e.GetProperty("event").GetString(), run.Event);
        Assert.Equal(e.GetProperty("run").GetInt32(), run.Number);
        Assert.Equal(e.GetProperty("venue").GetString(), run.Venue);
        Assert.Equal(e.GetProperty("vehicle").GetString(), run.Vehicle);
        Assert.Equal(e.GetProperty("evDate").GetString(), LegacyFormat.Date(run.EventStart));
        Assert.Equal(e.GetProperty("evTime").GetString(), LegacyFormat.Time(run.EventStart));
        Assert.Equal(e.GetProperty("date").GetString(), LegacyFormat.Date(run.RunStart));
        Assert.Equal(e.GetProperty("time").GetString(), LegacyFormat.Time(run.RunStart));
        Assert.Equal(e.GetProperty("rate").GetInt32(), run.SampleRate);
        Assert.Equal(e.GetProperty("samples").GetInt32(), run.Telemetry.Length);

        var laps = e.GetProperty("laps").EnumerateArray().ToList();
        Assert.Equal(laps.Select(l => l.GetProperty("id").GetString()), run.Laps.Select(l => l.Id));
        for (var i = 0; i < laps.Count; i++)
        {
            AssertLap(laps[i], run.Laps[i], context);
        }
    }

    private static void AssertLap(JsonElement e, Lap lap, string run)
    {
        var context = $"{run} lap {lap.Number}";
        Assert.Equal(e.GetProperty("n").GetInt32(), lap.Number);
        Close(e.GetProperty("time").GetDouble(), lap.Time, context);
        Close(e.GetProperty("t0").GetDouble(), lap.Start, context);
        Close(e.GetProperty("t1").GetDouble(), lap.End, context);
        Assert.Equal(e.GetProperty("i0").GetInt32(), lap.StartIndex);
        Assert.Equal(e.GetProperty("i1").GetInt32(), lap.EndIndex);
        Assert.Equal(e.GetProperty("invalid").GetBoolean(), lap.Invalid);
        Assert.Equal(e.GetProperty("crash").GetBoolean(), lap.Crashed);
        Assert.Equal(e.GetProperty("short").GetBoolean(), lap.CutShort);
        AssertNumbers(e.GetProperty("splits"), lap.Splits, context);
        AssertNumbers(e.GetProperty("splitD"), lap.SplitDistances, context);
        AssertNumbers(e.GetProperty("cover"), lap.QuarterCoverage, context);

        var crashes = e.GetProperty("crashes").EnumerateArray().ToList();
        Assert.Equal(crashes.Count, lap.Crashes.Count);
        for (var k = 0; k < crashes.Count; k++)
        {
            Close(crashes[k].GetProperty("d").GetDouble(), lap.Crashes[k].Distance, context);
            Close(crashes[k].GetProperty("t").GetDouble(), lap.Crashes[k].Time, context);
        }

        var trap = e.GetProperty("trap");
        if (trap.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(lap.SpeedTrap);
        }
        else
        {
            Assert.NotNull(lap.SpeedTrap);
            Close(trap.GetProperty("kmh").GetDouble(), lap.SpeedTrap.Kmh, context);
            Close(trap.GetProperty("d").GetDouble(), lap.SpeedTrap.Distance, context);
        }

        var ecu = e.GetProperty("ecu");
        if (ecu.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(lap.Ecu);
        }
        else
        {
            Assert.NotNull(lap.Ecu);
            AssertEcu(ecu.GetProperty("from"), lap.Ecu.Value.From, context);
            AssertEcu(ecu.GetProperty("to"), lap.Ecu.Value.To, context);
        }
    }

    private static void AssertEcu(JsonElement e, EcuSettings ecu, string context)
    {
        Close(e.GetProperty("t").GetDouble(), ecu.T, context);
        Close(e.GetProperty("d").GetDouble(), ecu.D, context);
        Assert.Equal(e.GetProperty("map").GetString(), ecu.Map);
        Assert.Equal(e.GetProperty("tc").GetInt32(), ecu.Tc);
        Assert.Equal(e.GetProperty("eb").GetInt32(), ecu.Eb);
        Assert.Equal(e.GetProperty("aw").GetInt32(), ecu.Aw);
    }

    private (Run Run, Lap Lap) FindLap(string id)
    {
        foreach (var run in data.Runs)
        {
            if (run.Laps.FirstOrDefault(l => l.Id == id) is { } lap)
            {
                return (run, lap);
            }
        }

        throw new KeyNotFoundException(id);
    }

    /// <summary>Numbers, with null standing for NaN (a sector with no time).</summary>
    private static void AssertNumbers(JsonElement expected, IReadOnlyList<double> actual, string context)
    {
        var values = expected.EnumerateArray().ToList();
        Assert.True(values.Count == actual.Count, $"{context}: {values.Count} values expected, {actual.Count} found");
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i].ValueKind == JsonValueKind.Null)
            {
                Assert.True(double.IsNaN(actual[i]), $"{context}[{i}]: NaN expected, {actual[i]} found");
            }
            else
            {
                Close(values[i].GetDouble(), actual[i], $"{context}[{i}]");
            }
        }
    }

    private static void AssertRounded(JsonElement expected, double[] actual, int digits, string context)
    {
        var values = expected.EnumerateArray().ToList();
        Assert.True(values.Count == actual.Length, $"{context}: {values.Count} points expected, {actual.Length} found");
        var halfUnit = 0.5 * Math.Pow(10, -digits);
        for (var i = 0; i < values.Count; i++)
        {
            var diff = Math.Abs(values[i].GetDouble() - actual[i]);
            Assert.True(diff <= halfUnit + 1e-9, $"{context}[{i}]: {values[i].GetDouble()} expected, {actual[i]} found");
        }
    }

    private static void Close(double expected, double actual, string context) =>
        Assert.True(Math.Abs(expected - actual) <= Tolerance * Math.Max(1, Math.Abs(expected)),
            $"{context}: {expected} expected, {actual} found");
}

/// <summary>Dates and times as the web viewer shows them: MM/dd/yy and HH:mm:ss.</summary>
internal static class LegacyFormat
{
    public static string Date(string? iso)
    {
        var parts = (iso ?? "")[..Math.Min(10, (iso ?? "").Length)].Split('-');
        return parts.Length == 3 ? $"{parts[1]}/{parts[2]}/{parts[0][2..]}" : "";
    }

    public static string Time(string? iso) => iso is { Length: >= 19 } ? iso[11..19] : iso is { Length: > 11 } ? iso[11..] : "";
}
