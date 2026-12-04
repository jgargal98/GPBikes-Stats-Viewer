using GpbStats.Core.Gpbstats;
using GpbStats.Core.Laps;

namespace GpbStats.Core.Tracks;

/// <summary>A line along the track, one point every <see cref="LapResampler.Step"/> metres.</summary>
public sealed record CentreLine(double[] X, double[] Y)
{
    public int Points => X.Length;

    /// <summary>
    /// The game's centre line walked every step from the first segment's start. The game
    /// documents "0 = north" and "negative radius = left" but not which way its axes run, so
    /// the convention used is the one that makes every segment end where the next one starts.
    /// </summary>
    public static CentreLine FromSegments(IReadOnlyList<TrackSegment> segments)
    {
        (int Heading, int Turn)[] conventions = [(1, 1), (1, -1), (-1, 1), (-1, -1)];
        var convention = conventions.MinBy(c => GapBetweenSegments(segments, c));

        var total = segments.Sum(s => s.Length);
        var n = Math.Max(2, (int)Math.Floor(total / LapResampler.Step));
        double[] x = new double[n], y = new double[n];
        var (k, start) = (0, 0.0);
        for (var i = 0; i < n; i++)
        {
            var d = i * LapResampler.Step;
            while (k < segments.Count - 1 && d > start + segments[k].Length)
            {
                start += segments[k].Length;
                k++;
            }

            (x[i], y[i]) = Walk(segments[k], convention, Math.Min(d - start, segments[k].Length));
        }

        return new CentreLine(x, y);
    }

    /// <summary>
    /// The line laid over a reference line of <paramref name="points"/> points indexed by lap
    /// distance: the game's line does not start at the finish line, so it is shifted to where
    /// it lies closest to the reference.
    /// </summary>
    public CentreLine AlignedTo(CentreLine reference, int points)
    {
        var (best, bestError) = (0, double.PositiveInfinity);
        for (var shift = 0; shift < Points; shift++)
        {
            double error = 0;
            for (var i = 0; i < points; i += 10)
            {
                var j = (i + shift) % Points;
                error += Math.Sqrt(Square(X[j] - reference.X[i]) + Square(Y[j] - reference.Y[i]));
                if (error >= bestError)
                {
                    break;
                }
            }

            if (error < bestError)
            {
                (best, bestError) = (shift, error);
            }
        }

        return new CentreLine(
            Enumerable.Range(0, points).Select(i => X[(i + best) % Points]).ToArray(),
            Enumerable.Range(0, points).Select(i => Y[(i + best) % Points]).ToArray());
    }

    /// <summary>Mean distance between this line and another of the same length, metres.</summary>
    public double MeanDistanceTo(CentreLine other)
    {
        double sum = 0;
        for (var i = 0; i < Points; i++)
        {
            sum += Math.Sqrt(Square(X[i] - other.X[i]) + Square(Y[i] - other.Y[i]));
        }

        return sum / Points;
    }

    private static double GapBetweenSegments(IReadOnlyList<TrackSegment> segments, (int, int) convention)
    {
        double gap = 0;
        for (var i = 0; i + 1 < segments.Count; i++)
        {
            var (x, y) = Walk(segments[i], convention, segments[i].Length);
            gap += Math.Sqrt(Square(x - segments[i + 1].X) + Square(y - segments[i + 1].Y));
        }

        return gap;
    }

    // Point at distance d into a segment
    private static (double X, double Y) Walk(TrackSegment s, (int Heading, int Turn) c, double d)
    {
        var phi = (90 - (c.Heading * s.Angle)) * Math.PI / 180;
        if (s.Type == 0 || s.Radius == 0)
        {
            return (s.X + (Math.Cos(phi) * d), s.Y + (Math.Sin(phi) * d));
        }

        var r = c.Turn * s.Radius;
        return (s.X + (r * (Math.Sin(phi + (d / r)) - Math.Sin(phi))), s.Y - (r * (Math.Cos(phi + (d / r)) - Math.Cos(phi))));
    }

    private static double Square(double v) => v * v;
}
