using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;


namespace GpbStats.Core.Analysis;

/// <summary>A corner of a lap, as resampled point indices.</summary>
/// <param name="Min">Slowest point, or the lean peak of a fast corner.</param>
/// <param name="Fast">Taken while accelerating: found by its lean, with no speed minimum.</param>
/// <param name="Previous">Last minimum of the corner before (0 for the first).</param>
/// <param name="From">Where the corner starts: the top speed before it, or the most upright point.</param>
/// <param name="To">Where it ends, which is where the next one starts.</param>
public sealed record Corner(int Min, bool Fast, int Previous, int From, int To);

/// <summary>How one lap rides a corner.</summary>
/// <param name="BrakeOn">Point where the front brake comes on; -1 if it does not.</param>
/// <param name="BrakeSpeed">Speed there, km/h.</param>
/// <param name="PeakBrake">Peak front brake pressure, bar.</param>
/// <param name="RearAir">Metres the rear wheel was in the air while braking (stoppie); null without surface data.</param>
/// <param name="Min">Slowest point.</param>
/// <param name="ExitSpeed">Speed 150 m after the corner's slowest point, km/h.</param>
/// <param name="Time">Time from the start of the corner to its end, seconds.</param>
/// <param name="Fell">The rider fell in this corner.</param>
public sealed record CornerRide(int BrakeOn, double? BrakeSpeed, double? PeakBrake, double? RearAir, int Min, double MinSpeed,
    double? Gear, double ExitSpeed, double Time, bool Fell);

/// <summary>Finds the corners of a lap and measures how laps ride them.</summary>
public static class Corners
{
    /// <summary>
    /// Corners of a lap. Most are speed minima at least 10 km/h below the speed on both
    /// sides, with minima closer than 150 m (a chicane) taken as one. Fast corners taken while
    /// accelerating have no minimum, so a lean peak over 35° far from any of them counts too.
    /// Corners are split at the top speed between them, or where the bike is most upright when
    /// a fast corner is involved, so together they cover the lap.
    /// </summary>
    public static IReadOnlyList<Corner> Of(ResampledLap lap)
    {
        var speed = lap.Channels["speed"];
        var n = speed.Length;
        var v = Smooth(speed);
        var lean = lap.Channels.TryGetValue("lean", out var l) ? Smooth(l) : null;

        List<int> mins = [];
        for (var i = 1; i < n - 1; i++)
        {
            var lowest = true;
            for (var j = Math.Max(0, i - Points(50)); j <= Math.Min(n - 1, i + Points(50)); j++)
            {
                if (v[j] < v[i])
                {
                    lowest = false;
                    break;
                }
            }

            if (lowest && (mins.Count == 0 || i - mins[^1] > Points(50)))
            {
                mins.Add(i);
            }
        }

        int Top(int a, int b)
        {
            var k = a;
            for (var i = a; i <= b; i++)
            {
                if (v[i] > v[k])
                {
                    k = i;
                }
            }

            return k;
        }

        int Upright(int a, int b)
        {
            var k = a;
            for (var i = a; i <= b; i++)
            {
                if (lean![i] < lean[k])
                {
                    k = i;
                }
            }

            return k;
        }

        // Keep the minima with a real drop on both sides
        mins = mins.Where((m, k) =>
        {
            var a = k > 0 ? mins[k - 1] : 0;
            var b = k < mins.Count - 1 ? mins[k + 1] : n - 1;
            return v[Top(a, m)] - v[m] >= 10 && v[Top(m, b)] - v[m] >= 10;
        }).ToList();

        List<(int Min, int First, int Last, bool Fast)> corners = [];
        foreach (var m in mins)
        {
            if (corners.Count > 0 && m - corners[^1].Last <= Points(150))
            {
                var p = corners[^1];
                corners[^1] = (v[m] < v[p.Min] ? m : p.Min, p.First, m, p.Fast);
            }
            else
            {
                corners.Add((m, m, m, false));
            }
        }

        if (lean is not null)
        {
            for (var i = 0; i < n; i++)
            {
                if (lean[i] >= 35 && LocalMax(lean, i, Points(100)) &&
                    corners.All(c => i < c.First - Points(250) || i > c.Last + Points(250)) &&
                    !corners.Any(c => c.Fast && Math.Abs(c.Min - i) < Points(200)))
                {
                    corners.Add((i, i, i, true));
                }
            }
        }

        corners = [.. corners.OrderBy(c => c.Min)];
        int Cut((int Min, int First, int Last, bool Fast) a, (int Min, int First, int Last, bool Fast) b) =>
            (a.Fast || b.Fast) && lean is not null ? Upright(a.Last, b.First) : Top(a.Last, b.First);

        return corners.Select((c, k) => new Corner(
            c.Min,
            c.Fast,
            k > 0 ? corners[k - 1].Last : 0,
            k > 0 ? Cut(corners[k - 1], c) : c.Fast && lean is not null ? Upright(0, c.First) : Top(0, c.First),
            k < corners.Count - 1 ? Cut(c, corners[k + 1]) : c.Fast && lean is not null ? Upright(c.Last, n - 1) : Top(c.Last, n - 1)))
            .ToList();
    }

    /// <summary>How a lap rides one of another lap's corners.</summary>
    /// <param name="crashes">Where the lap's crashes happened, metres; none for an ideal lap.</param>
    public static CornerRide Ride(ResampledLap lap, IEnumerable<Crash> crashes, Corner c)
    {
        var (speed, fb, time) = (lap.Channels["speed"], lap.Channels["fb"], lap.Time);
        var n = time.Length;
        int from = c.From, to = Math.Min(n - 1, c.To);

        // Slowest point: anywhere in the corner, or around the lean peak in a fast corner
        int s0 = c.Fast ? Math.Max(from, c.Min - Points(100)) : from, s1 = c.Fast ? Math.Min(to, c.Min + Points(100)) : to;
        var min = s0;
        for (var i = s0; i <= s1; i++)
        {
            if (speed[i] < speed[min])
            {
                min = i;
            }
        }

        // Brake point: walk back from the slowest point through the braking (gaps under 80 m,
        // as in a chicane) to where it started, which can be just before the corner's top
        // speed. A fast corner only counts braking inside it.
        var limit = c.Fast ? from : Math.Max(c.Previous, from - Points(200));
        int on = -1, gap = 0;
        for (var i = min; i >= limit; i--)
        {
            if (fb[i] > 1)
            {
                on = i;
                gap = 0;
            }
            else if (on >= 0 && ++gap > Points(80))
            {
                break;
            }
        }

        if (on > min)
        {
            on = -1;
        }

        int peak = on;
        double? air = null;
        if (on >= 0)
        {
            for (var i = on; i <= min; i++)
            {
                if (fb[i] > fb[peak])
                {
                    peak = i;
                }
            }

            if (lap.Channels.TryGetValue("matr", out var rear))
            {
                air = 0;
                for (var i = on; i <= min; i++)
                {
                    air += rear[i] == 0 ? LapResampler.Step : 0;
                }
            }
        }

        var exit = Math.Min(to, c.Min + Points(150));
        var fell = crashes.Any(x => x.Distance >= from * LapResampler.Step && x.Distance <= to * LapResampler.Step);
        lap.Channels.TryGetValue("gear", out var gear);
        return new CornerRide(on, on >= 0 ? speed[on] : null, on >= 0 ? fb[peak] : null, air, min, speed[min], gear?[min],
            speed[exit], time[to] - time[from], fell);
    }

    private static int Points(double metres) => (int)JsMath.Round(metres / LapResampler.Step);

    // Average of the absolute values over about 20 m
    private static double[] Smooth(double[] a)
    {
        var n = a.Length;
        return a.Select((_, i) =>
        {
            double sum = 0;
            var count = 0;
            for (var j = Math.Max(0, i - 5); j <= Math.Min(n - 1, i + 5); j++)
            {
                sum += Math.Abs(a[j]);
                count++;
            }

            return sum / count;
        }).ToArray();
    }

    private static bool LocalMax(double[] a, int i, int window)
    {
        for (var j = Math.Max(0, i - window); j <= Math.Min(a.Length - 1, i + window); j++)
        {
            if (a[j] > a[i])
            {
                return false;
            }
        }

        return true;
    }
}
