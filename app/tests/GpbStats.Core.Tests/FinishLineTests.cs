using GpbStats.Core.Gpbstats;

namespace GpbStats.Core.Tests;

public sealed class FinishLineTests
{
    private static readonly double[] Recorded = [0, 1, 2, 3, 4];

    [Fact]
    public void A_crossing_close_to_the_logged_time_is_interpolated()
    {
        // 990 m, then 10 m on a 1000 m track: the line is halfway between t=2 and t=3
        var line = new FinishLine(Recorded, [970, 980, 990, 10, 20], 1000);

        Assert.Equal(2.5, line.Nearest(3.2), 9);
    }

    [Fact]
    public void Without_a_crossing_near_it_the_logged_time_is_kept()
    {
        var line = new FinishLine(Recorded, [100, 200, 150, 250, 300], 1000);

        Assert.Equal(3.2, line.Nearest(3.2));
    }
}
