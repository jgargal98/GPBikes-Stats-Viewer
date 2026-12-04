using GpbStats.Core.Telemetry;

namespace GpbStats.Core.Sessions;

/// <summary>How much of each quarter of the track a lap actually rode, to spot cut tracks.</summary>
internal static class QuarterCoverage
{
    private const int Quarters = 4;

    /// <summary>
    /// Distance covered (speed × time) in each quarter between two samples, divided by the
    /// quarter's length. Quarters are measured on the furthest distance the run reached.
    /// </summary>
    public static double[] Of(TelemetryTable telemetry, int startIndex, int endIndex, double runMaxDistance)
    {
        double[] time = telemetry[Columns.Time], distance = telemetry[Columns.Distance], speed = telemetry[Columns.Speed];
        var quarter = runMaxDistance / Quarters;
        var ridden = new double[Quarters];
        for (var i = startIndex; i < endIndex; i++)
        {
            var q = Math.Min(Quarters - 1, Math.Floor(distance[i] / quarter));
            if (q >= 0)
            {
                ridden[(int)q] += speed[i] / 3.6 * (time[i + 1] - time[i]);
            }
        }

        return Array.ConvertAll(ridden, r => r / quarter);
    }
}
