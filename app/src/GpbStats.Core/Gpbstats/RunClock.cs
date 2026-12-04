namespace GpbStats.Core.Gpbstats;

/// <summary>A recorded on-track time and the true time it corresponds to.</summary>
internal readonly record struct ClockPoint(double Recorded, double True);

/// <summary>
/// Pins a run's recorded clock to the official timing: a piecewise-linear map through the
/// anchors (lap starts, splits, finish lines), and a plain offset before the first and after
/// the last. What is left between anchors is only the 20 ms sampling.
/// </summary>
internal sealed class RunClock
{
    private readonly ClockPoint[] _anchors;

    public RunClock(IReadOnlyList<ClockPoint> anchors)
    {
        // Anchors that do not move forward (two events at the same instant) are dropped
        _anchors = anchors.Where((a, i) => i == 0 || a.Recorded > anchors[i - 1].Recorded + 1e-4).ToArray();
    }

    public double ToTrue(double recorded)
    {
        if (_anchors.Length == 0)
        {
            return recorded;
        }

        var first = _anchors[0];
        if (recorded <= first.Recorded)
        {
            return recorded - first.Recorded + first.True;
        }

        for (var k = 1; k < _anchors.Length; k++)
        {
            if (recorded <= _anchors[k].Recorded)
            {
                var (a, b) = (_anchors[k - 1], _anchors[k]);
                return a.True + ((recorded - a.Recorded) * (b.True - a.True) / (b.Recorded - a.Recorded));
            }
        }

        var last = _anchors[^1];
        return recorded - last.Recorded + last.True;
    }
}
