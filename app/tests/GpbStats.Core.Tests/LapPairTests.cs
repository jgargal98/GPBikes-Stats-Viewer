using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;
using GpbStats.Core.Telemetry;

namespace GpbStats.Core.Tests;

public sealed class LapPairTests
{
    private static RunLap Lap(string id, string bike, double time) =>
        new(new Run
        {
            Name = "e#r1",
            Event = "e",
            Number = 1,
            Venue = "T",
            Vehicle = bike,
            EventStart = null,
            RunStart = null,
            Conditions = RunConditions.FromCodes(1, 1, 0, 20, 30, null),
            SampleRate = 50,
            Telemetry = new TelemetryTable(new Dictionary<string, double[]>()),
            Laps = [],
        },
        new Lap
        {
            Id = id,
            Number = 1,
            Time = time,
            Start = 0,
            End = time,
            StartIndex = 0,
            EndIndex = 0,
            Invalid = false,
            Splits = [],
            SplitDistances = [],
            Crashes = [],
            SpeedTrap = null,
            Ecu = null,
            QuarterCoverage = [1, 1, 1, 1],
        });

    [Fact]
    public void A_is_the_fastest_lap_that_counts_and_B_the_fastest_on_another_bike()
    {
        var laps = new[] { Lap("cut", "R1", 99), Lap("best", "R1", 100), Lap("next", "R1", 101), Lap("other", "M1", 102) };

        var (a, b) = LapPair.Default(laps, l => l.Lap.Id != "cut");

        Assert.Equal(("best", "other"), (a, b));
    }

    [Fact]
    public void With_one_bike_B_is_the_next_fastest()
    {
        var laps = new[] { Lap("best", "R1", 100), Lap("next", "R1", 101) };

        Assert.Equal(("best", "next"), LapPair.Default(laps, _ => true));
    }

    [Fact]
    public void With_no_lap_counting_A_is_the_fastest_anyway() =>
        Assert.Equal(("fast", null), LapPair.Default([Lap("fast", "R1", 100)], _ => false));

    [Fact]
    public void No_laps_no_pair() => Assert.Equal((null, null), LapPair.Default([], _ => true));
}
