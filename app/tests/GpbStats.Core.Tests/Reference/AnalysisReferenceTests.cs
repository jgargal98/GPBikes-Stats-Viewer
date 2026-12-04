using System.Text.Json;
using GpbStats.Core.Analysis;
using GpbStats.Core.Laps;
using GpbStats.Core.Tracks;

namespace GpbStats.Core.Tests.Reference;

/// <summary>
/// Ideal laps, corners and crashes must match the web viewer for the real sessions in
/// reference/fixtures (reference/README.md).
/// </summary>
[Collection(ReferenceGroup.Name)]
public sealed class AnalysisReferenceTests(ReferenceData data)
{
    private const double Tolerance = 1e-6;

    [Fact]
    public void Off_track_distances_match()
    {
        foreach (var e in data.Expected("venues.json").EnumerateArray())
        {
            var laps = TrackLapsOf(e.GetProperty("venue").GetString()!);
            foreach (var lap in e.GetProperty("laps").EnumerateArray())
            {
                var ridden = laps.Lap(lap.GetProperty("id").GetString()!)!;
                Assert.Equal(lap.GetProperty("offMetres").GetDouble(), laps.OffMetres(ridden));
            }
        }
    }

    [Fact]
    public void Ideal_laps_match()
    {
        var expected = data.Expected("ideals.json").EnumerateArray().ToList();
        var actual = data.Runs.Select(r => r.Venue).Distinct().SelectMany(v => TrackLapsOf(v).IdealLaps()).ToList();

        Assert.Equal(expected.Select(e => e.GetProperty("id").GetString()).Order(), actual.Select(a => a.Id).Order());
        foreach (var e in expected)
        {
            var ideal = actual.Single(a => a.Id == e.GetProperty("id").GetString());
            Assert.Equal(e.GetProperty("micro").GetBoolean(), ideal.Slices);
            Assert.Equal(e.GetProperty("vehicle").GetString(), ideal.Bike);
            Assert.Equal(e.GetProperty("time").GetDouble(), ideal.Time, Tolerance);
            Assert.Equal(e.GetProperty("fr").EnumerateArray().Select(f => f.GetDouble()), ideal.Boundaries);

            var parts = e.GetProperty("src").EnumerateArray().ToList();
            Assert.Equal(parts.Select(p => p.GetProperty("lap").GetString()), ideal.Parts.Select(p => p.Lap.Id));
            for (var k = 0; k < parts.Count; k++)
            {
                Assert.Equal(parts[k].GetProperty("v").GetDouble(), ideal.Parts[k].Time, Tolerance);
            }

            // The stitched lap, to 0.1 ms
            var time = TrackLaps.Stitch(ideal).Time;
            var t = e.GetProperty("t").EnumerateArray().ToList();
            Assert.Equal(t.Count, time.Length);
            for (var g = 0; g < t.Count; g++)
            {
                Assert.Equal(t[g].GetDouble(), Math.Round(time[g], 4), 4);
            }
        }
    }

    [Fact]
    public void Corners_match()
    {
        foreach (var e in data.Expected("corners.json").EnumerateArray())
        {
            var laps = TrackLapsOf(e.GetProperty("venue").GetString()!);
            foreach (var own in e.GetProperty("own").EnumerateObject())
            {
                var corners = Corners.Of(laps.Lap(own.Name)!.Resampled);
                Assert.Equal(own.Value.EnumerateArray().Select(CornerOf), corners);
            }

            var reference = Corners.Of(laps.Lap(e.GetProperty("reference").GetString()!)!.Resampled);
            foreach (var rides in e.GetProperty("rides").EnumerateObject())
            {
                var lap = laps.Lap(rides.Name)!;
                var expected = rides.Value.EnumerateArray().ToList();
                Assert.Equal(expected.Count, reference.Count);
                for (var k = 0; k < reference.Count; k++)
                {
                    AssertRide(expected[k], Corners.Ride(lap.Resampled, lap.Lap.Crashes, reference[k]), $"{lap.Id} corner {k}");
                }
            }
        }
    }

    [Fact]
    public void Crashes_match()
    {
        foreach (var e in data.Expected("crashes.json").EnumerateArray())
        {
            var lapId = e.GetProperty("lap").GetString()!;
            var run = data.Runs.Single(r => r.Laps.Any(l => l.Id == lapId));
            var lap = run.Laps.Single(l => l.Id == lapId);
            var crash = lap.Crashes.Single(c => Math.Abs(c.Distance - e.GetProperty("crash").GetProperty("d").GetDouble()) < 1e-9);
            var laps = TrackLapsOf(run.Venue);

            var info = Crashes.Info(run, lap, crash);
            var x = e.GetProperty("info");
            Close(x, "d", info.At);
            Close(x, "d0", info.From);
            Close(x, "d1", info.To);
            Close(x, "speed", info.Speed);
            Close(x, "lean", info.Lean);
            Close(x, "fb", info.FrontBrake);
            Close(x, "thr", info.Throttle);
            Close(x, "gear", info.Gear);
            AssertPeaks(x.GetProperty("pk"), info.Peaks.Lean, info.Peaks.FrontBrake, info.Peaks.FrontLock, info.Peaks.RearSpin,
                info.Peaks.RearAir);

            var clean = Crashes.Clean(
                laps.Laps.Where(l => !l.Lap.Crashed && !laps.Excluded(l)).Select(l => l.Resampled).ToList(), laps.Track.Length, info);
            var c = e.GetProperty("clean");
            if (c.ValueKind == JsonValueKind.Null)
            {
                Assert.Null(clean);
            }
            else
            {
                Assert.NotNull(clean);
                Close(c, "speed", clean.Speed);
                Close(c, "lean", clean.Lean);
                Close(c, "fb", clean.FrontBrake);
                Close(c, "thr", clean.Throttle);
                Close(c, "gear", clean.Gear);
                Assert.Equal(c.GetProperty("n").GetInt32(), clean.Laps);
                AssertPeaks(c.GetProperty("pk"), clean.Peaks.Lean, clean.Peaks.FrontBrake, clean.Peaks.FrontLock,
                    clean.Peaks.RearSpin, clean.Peaks.RearAir);
            }

            var flags = Crashes.Flags(info, clean);
            var f = e.GetProperty("flags");
            Assert.Equal(
                new CrashFlags(f.GetProperty("frontLock").GetBoolean(), f.GetProperty("rearSpin").GetBoolean(),
                    f.GetProperty("rearAir").GetBoolean(), f.GetProperty("fb").GetBoolean(), f.GetProperty("lean").GetBoolean(),
                    f.GetProperty("speed").GetBoolean(), f.GetProperty("gear").GetBoolean()),
                flags);
        }
    }

    // The track's laps in the web viewer's order, judged without any choice made by hand
    private TrackLaps TrackLapsOf(string venue)
    {
        var track = Track.Of(venue, data.Runs);
        var laps = track.Runs.SelectMany(r => r.Laps.Select(l => new RiddenLap(r, l, LapResampler.Resample(r, l, track.Length))))
            .ToList();
        var model = TrackModel.Build(laps.Select(l => (l.Run, l.Lap, l.Resampled)));
        return new TrackLaps(track, laps, model, LapChoices.None, track.SectorBoundaries);
    }

    private static Corner CornerOf(JsonElement c) => new(c.GetProperty("min").GetInt32(), c.GetProperty("fast").GetBoolean(),
        c.GetProperty("prev").GetInt32(), c.GetProperty("w0").GetInt32(), c.GetProperty("w1").GetInt32());

    private static void AssertRide(JsonElement e, CornerRide ride, string context)
    {
        Assert.True(e.GetProperty("on").GetInt32() == ride.BrakeOn, context + " brake point");
        Close(e, "onV", ride.BrakeSpeed);
        Close(e, "peakB", ride.PeakBrake);
        Close(e, "air", ride.RearAir);
        Assert.True(e.GetProperty("min").GetInt32() == ride.Min, context + " slowest point");
        Close(e, "minV", ride.MinSpeed);
        Close(e, "gear", ride.Gear);
        Close(e, "exV", ride.ExitSpeed);
        Close(e, "time", ride.Time);
        Assert.True(e.GetProperty("fell").GetBoolean() == ride.Fell, context + " fell");
    }

    private static void AssertPeaks(JsonElement e, double? lean, double? brake, double? frontLock, double? rearSpin, double? rearAir)
    {
        Close(e, "lean", lean);
        Close(e, "fb", brake);
        Close(e, "frontLock", frontLock);
        Close(e, "rearSpin", rearSpin);
        Close(e, "rearAir", rearAir);
    }

    private static void Close(JsonElement e, string name, double? actual)
    {
        var value = e.GetProperty(name);
        if (value.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.True(Math.Abs(value.GetDouble() - actual.Value) <= Tolerance * Math.Max(1, Math.Abs(actual.Value)),
            $"{name}: expected {value.GetDouble()}, got {actual}");
    }
}
