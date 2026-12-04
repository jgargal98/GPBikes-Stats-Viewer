using System.Globalization;
using System.Text;
using GpbStats.Core.Gpbstats;
using GpbStats.Core.Tracks;

namespace GpbStats.Core.Tests;

public sealed class GpbstatsReaderTests
{
    private const double TrackLength = 1000;

    [Theory]
    [InlineData("gpbstats 0.5")]
    [InlineData("gpbstats 1.2")]
    public void Other_plugin_versions_are_skipped(string plugin)
    {
        var result = GpbstatsReader.Read("e.jsonl", Header(plugin), Csv(Lap(run: 1, laps: 1)));

        Assert.Empty(result.Runs);
        Assert.Contains(plugin, result.SkippedBecause, StringComparison.Ordinal);
    }

    [Fact]
    public void A_log_without_header_is_skipped()
    {
        var result = GpbstatsReader.Read("e.jsonl", Line("""{"type":"run","run":1}"""), Csv(Lap(run: 1, laps: 1)));

        Assert.Empty(result.Runs);
        Assert.NotNull(result.SkippedBecause);
    }

    [Fact]
    public void An_event_with_no_run_has_no_runs()
    {
        var result = GpbstatsReader.Read("e.jsonl", Header(), Csv([]));

        Assert.Empty(result.Runs);
        Assert.Null(result.SkippedBecause);
    }

    [Fact]
    public void A_run_with_fewer_than_two_samples_is_dropped()
    {
        var csv = Csv([new Sample(1, 0, 0.5, 10, 100)]);

        var result = GpbstatsReader.Read("e.jsonl", Header() + RunLine(1), csv);

        Assert.Empty(result.Runs);
    }

    [Fact]
    public void An_untimed_lap_gives_a_run_without_laps()
    {
        var log = Header() + RunLine(1) + LapLine(run: 1, t: 50, lap: 1, timeMs: 0);

        var run = Assert.Single(GpbstatsReader.Read("e.jsonl", log, Csv(Lap(run: 1, laps: 1))).Runs);

        Assert.Empty(run.Laps);
        Assert.Equal("e.jsonl#r1", run.Name);
    }

    [Fact]
    public void Lap_times_are_the_official_ones_even_when_the_samples_drift()
    {
        // Samples every 20 ms for two laps of 50 s; the game times the second lap at 49.900 s
        var log = Header() + RunLine(1) + LapLine(run: 1, t: 50, lap: 1, timeMs: 50000) + LapLine(run: 1, t: 100, lap: 2, timeMs: 49900);

        var run = Assert.Single(GpbstatsReader.Read("e.jsonl", log, Csv(Lap(run: 1, laps: 2))).Runs);

        Assert.Equal([1, 2], run.Laps.Select(l => l.Number));
        Assert.Equal(49.9, run.Laps[1].End - run.Laps[1].Start, 9);
        Assert.Equal(run.Laps[0].End, run.Laps[1].Start, 9);
    }

    [Fact]
    public void Lines_with_a_missing_field_are_dropped()
    {
        var csv = Csv(Lap(run: 1, laps: 1)) + "1,0,1.5\n";
        var log = Header() + RunLine(1) + LapLine(run: 1, t: 50, lap: 1, timeMs: 50000);

        var run = Assert.Single(GpbstatsReader.Read("e.jsonl", log, csv).Runs);

        Assert.Equal(Lap(run: 1, laps: 1).Count, run.Telemetry.Length);
    }

    [Fact]
    public void Tracks_without_recorded_splits_get_four_equal_sectors()
    {
        var log = Header() + RunLine(1) + LapLine(run: 1, t: 50, lap: 1, timeMs: 50000);
        var runs = GpbstatsReader.Read("e.jsonl", log, Csv(Lap(run: 1, laps: 1))).Runs;

        var track = Track.Of("Test track", runs);

        Assert.Null(track.OfficialSplits);
        Assert.Equal([0, 0.25, 0.5, 0.75, 1], track.SectorBoundaries);
        // The rider can pick another count of equal sectors there
        Assert.Equal([0, 1 / 3.0, 2 / 3.0, 1], track.Boundaries(3));
    }

    private sealed record Sample(int Run, int Lap, double Time, double Distance, double Speed);

    // Constant 72 km/h (20 m/s) around a 1000 m track: one lap every 50 s, sampled every 20 ms
    private static List<Sample> Lap(int run, int laps)
    {
        List<Sample> samples = [];
        for (var i = 0; i <= laps * 2500; i++)
        {
            var t = 0.5 + (i * 0.02);
            samples.Add(new Sample(run, i / 2500, t, (t - 0.5) * 20 % TrackLength, 72));
        }

        return samples;
    }

    private static string Csv(IEnumerable<Sample> samples)
    {
        var text = new StringBuilder("Run,Lap,Time,Distance,Speed\n");
        foreach (var s in samples)
        {
            text.Append(CultureInfo.InvariantCulture, $"{s.Run},{s.Lap},{s.Time},{s.Distance},{s.Speed}\n");
        }

        return text.ToString();
    }

    private static string Header(string plugin = "gpbstats 1.1") =>
        Line($$"""{"type":"event","at":"2026-12-03T12:00:00","plugin":"{{plugin}}","rider":"Me","bike":"Bike","track":"Test track","trackLength":{{TrackLength}}}""");

    private static string RunLine(int run) => Line($$"""{"type":"run","at":"2026-12-03T12:01:00","run":{{run}}}""");

    private static string LapLine(int run, double t, int lap, int timeMs) =>
        Line(string.Create(CultureInfo.InvariantCulture,
            $$"""{"type":"lap","run":{{run}},"t":{{t + 0.5}},"lap":{{lap}},"timeMs":{{timeMs}},"invalid":0}"""));

    private static string Line(string json) => json + "\n";
}
