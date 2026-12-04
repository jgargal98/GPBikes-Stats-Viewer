using GpbStats.Core.Timing;

namespace GpbStats.Core.Tests;

public sealed class GameClockTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(0.5)]
    [InlineData(1)]
    public void Times_up_to_one_second_are_kept(double recorded) =>
        Assert.Equal(recorded, GameClock.ToRealTime(recorded));

    [Fact]
    public void NaN_passes_through() => Assert.True(double.IsNaN(GameClock.ToRealTime(double.NaN)));

    [Fact]
    public void From_256_s_the_recorded_clock_runs_0_71_percent_fast()
    {
        // In [256, 512) the float stores each 2 ms step as 66 units of 2^-15 s
        var storedStep = 66 * Math.Pow(2, -15);
        var real = GameClock.ToRealTime(512) - GameClock.ToRealTime(256);

        Assert.Equal(256 * 0.002 / storedStep, real, 9);
        Assert.InRange(256 / real, 1.0070, 1.0072);
    }

    [Fact]
    public void From_1024_s_the_recorded_clock_runs_2_34_percent_slow()
    {
        var real = GameClock.ToRealTime(2048) - GameClock.ToRealTime(1024);

        Assert.InRange(1024 / real, 0.9765, 0.9767);
    }

    [Fact]
    public void Real_time_is_continuous_across_bands()
    {
        foreach (var edge in new[] { 2.0, 64, 256, 1024 })
        {
            var below = GameClock.ToRealTime(edge - 1e-9);
            var above = GameClock.ToRealTime(edge);
            Assert.Equal(below, above, 6);
        }
    }
}
