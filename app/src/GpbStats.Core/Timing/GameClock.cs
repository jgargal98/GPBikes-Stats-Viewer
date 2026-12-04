namespace GpbStats.Core.Timing;

/// <summary>
/// Undoes the drift of GP Bikes' on-track clock.
/// </summary>
/// <remarks>
/// The game keeps on-track time as a 32-bit float that grows by one 2 ms physics step at a
/// time. Below 256 s every step lands exactly; from 256 s each one is stored about 0.71% too
/// long and from 1024 s 2.34% too short, because of float rounding. Within each power-of-two
/// band the stored step is fixed, so real time is a piecewise-linear function of the recorded one.
/// </remarks>
public static class GameClock
{
    private const double PhysicsStep = 0.002;

    /// <summary>Real seconds on track for a time recorded by the game.</summary>
    public static double ToRealTime(double recorded)
    {
        // Exact up to 1 s, and passes NaN through
        if (!(recorded > 1))
        {
            return recorded;
        }

        double real = 1;
        for (var exponent = 0; ; exponent++)
        {
            double low = Math.Pow(2, exponent), high = Math.Pow(2, exponent + 1);
            double ulp = Math.Pow(2, exponent - 23);
            double storedStep = JsMath.Round(PhysicsStep / ulp) * ulp;
            if (recorded < high)
            {
                return real + ((recorded - low) * PhysicsStep / storedStep);
            }

            real += (high - low) * PhysicsStep / storedStep;
        }
    }
}
