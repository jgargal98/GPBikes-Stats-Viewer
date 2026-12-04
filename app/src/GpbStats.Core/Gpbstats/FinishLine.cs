namespace GpbStats.Core.Gpbstats;

/// <summary>Finish-line crossings found in a run's telemetry, where the track distance wraps to zero.</summary>
internal sealed class FinishLine(double[] recorded, double[] distance, double trackLength)
{
    // The logged crossing is trusted unless the telemetry shows one this close to it
    private const double MaxCorrectionSeconds = 2;

    /// <summary>
    /// The crossing nearest a logged time, interpolated between the two samples around it,
    /// or the logged time itself if no crossing is close enough.
    /// </summary>
    public double Nearest(double near)
    {
        double? best = null;
        for (var i = 1; i < recorded.Length; i++)
        {
            // Only a drop of more than half a lap is the line; smaller ones are resets after a crash
            if (distance[i] >= distance[i - 1] - (trackLength / 2))
            {
                continue;
            }

            double before = trackLength - distance[i - 1], after = distance[i];
            var crossing = recorded[i - 1] + ((recorded[i] - recorded[i - 1]) * before / Math.Max(1e-6, before + after));
            if (best is null || Math.Abs(crossing - near) < Math.Abs(best.Value - near))
            {
                best = crossing;
            }
        }

        return best is { } b && Math.Abs(b - near) < MaxCorrectionSeconds ? b : near;
    }
}
