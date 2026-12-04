using GpbStats.Core.Gpbstats;

namespace GpbStats.Core.Tests;

public sealed class RunClockTests
{
    private readonly RunClock _clock = new([new(10, 100), new(20, 109), new(20.00001, 500), new(30, 119)]);

    [Theory]
    [InlineData(10, 100)]
    [InlineData(15, 104.5)] // between anchors: linear
    [InlineData(25, 114)]
    [InlineData(5, 95)] // before the first: plain offset
    [InlineData(40, 129)] // after the last: plain offset
    public void Maps_recorded_time_through_the_anchors(double recorded, double expected) =>
        Assert.Equal(expected, _clock.ToTrue(recorded), 9);

    [Fact]
    public void Without_anchors_time_is_unchanged() => Assert.Equal(42, new RunClock([]).ToTrue(42));
}
