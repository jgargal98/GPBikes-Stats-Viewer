using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;
using GpbStats.Core.Telemetry;


namespace GpbStats.Core.Analysis;

/// <summary>
/// The worst moments before a crash: lean (up to the snapshot), front brake, front wheel
/// locking (most negative slip, %), rear wheel spinning under throttle (%), and metres the
/// rear wheel was in the air (stoppie).
/// </summary>
public sealed record CrashPeaks(double Lean, double FrontBrake, double FrontLock, double RearSpin, double RearAir);

/// <summary>
/// A crash as the data shows it. The game calls a crash late, with the bike already going
/// down, so the snapshot is taken half a second earlier and the peaks cover the 3 seconds up
/// to the call.
/// </summary>
/// <param name="At">Where the snapshot is, metres.</param>
/// <param name="From">Start of the stretch the peaks cover, metres.</param>
/// <param name="To">Its end, metres.</param>
public sealed record CrashInfo(double At, double From, double To, double Speed, double? Lean, double? FrontBrake, double? Throttle,
    double? Gear, CrashPeaks Peaks);

/// <summary>The laps without a crash at the same place: median snapshot and median peaks over the same stretch.</summary>
/// <param name="Laps">How many laps that is.</param>
public sealed record CleanLaps(double? Speed, double? Lean, double? FrontBrake, double? Throttle, double? Gear, int Laps,
    CleanPeaks Peaks);

public sealed record CleanPeaks(double? Lean, double? FrontBrake, double? FrontLock, double? RearSpin, double? RearAir);

/// <summary>What the crash lap did clearly beyond the clean laps at that spot.</summary>
public sealed record CrashFlags(bool FrontLock, bool RearSpin, bool RearAir, bool FrontBrake, bool Lean, bool Speed, bool Gear);

/// <summary>Works out what happened in a crash and how it differs from the laps that got through.</summary>
public static class Crashes
{
    /// <summary>A crash of a lap, from the run's raw telemetry.</summary>
    public static CrashInfo Info(Run run, Lap lap, Crash crash)
    {
        var table = run.Telemetry;
        double[] t = table[Columns.Time], d = table[Columns.Distance], speed = table[Columns.Speed];
        double[]? Column(string name) => table.TryGet(name, out var c) ? c : null;
        var (lean, fb, thr, fw, rw, matr, gear) = (Column("Lean"), Column("FrontBrake"), Column("Throttle"), Column("FrontWheel"),
            Column("RearWheel"), Column("MatR"), Column("Gear"));

        var i = lap.StartIndex;
        while (i < lap.EndIndex && t[i] < crash.Time)
        {
            i++;
        }

        int At(double time)
        {
            var k = i;
            while (k > lap.StartIndex && t[k] > time)
            {
                k--;
            }

            return k;
        }

        int f = At(crash.Time - 0.5), w0 = At(crash.Time - 3), w1 = At(crash.Time - 0.25);
        double peakLean = 0, peakBrake = 0, frontLock = 0, rearSpin = 0, rearAir = 0;
        for (var k = w0; k <= w1; k++)
        {
            if (k <= f)
            {
                peakLean = Math.Max(peakLean, Math.Abs(lean?[k] ?? 0));
            }

            peakBrake = Math.Max(peakBrake, fb?[k] ?? 0);
            if (fw is not null)
            {
                frontLock = Math.Min(frontLock, Slip(fw[k], speed[k]));
            }

            if (rw is not null && thr is not null && thr[k] > 15)
            {
                rearSpin = Math.Max(rearSpin, Slip(rw[k], speed[k]));
            }

            if (matr is not null && matr[k] == 0 && k > w0)
            {
                rearAir += Math.Max(0, d[k] - d[k - 1]);
            }
        }

        return new CrashInfo(d[f], d[w0], d[w1], speed[f], lean is null ? null : Math.Abs(lean[f]), fb?[f], thr?[f], gear?[f],
            new CrashPeaks(peakLean, peakBrake, frontLock, rearSpin, rearAir));
    }

    /// <summary>
    /// The same stretch on the laps without a crash (and not excluded), resampled on a track
    /// of <paramref name="trackLength"/> metres; null if there are none.
    /// </summary>
    public static CleanLaps? Clean(IReadOnlyList<ResampledLap> laps, double trackLength, CrashInfo crash)
    {
        if (laps.Count == 0)
        {
            return null;
        }

        int G(double distance) => Math.Min((int)Math.Floor(trackLength / LapResampler.Step),
            Math.Max(0, (int)JsMath.Round(distance / LapResampler.Step)));
        int gf = G(crash.At), g0 = G(crash.From), g1 = Math.Max(g0, G(crash.To));

        var each = laps.Select(r =>
        {
            var ch = r.Channels;
            ch.TryGetValue("lean", out var lean);
            ch.TryGetValue("fw", out var fw);
            ch.TryGetValue("rw", out var rw);
            ch.TryGetValue("matr", out var matr);
            ch.TryGetValue("gear", out var gear);
            double[] speed = ch["speed"], fb = ch["fb"], thr = ch["thr"];
            double peakLean = 0, peakBrake = 0, frontLock = 0, rearSpin = 0, rearAir = 0;
            for (var k = g0; k <= g1; k++)
            {
                if (k <= gf && lean is not null)
                {
                    peakLean = Math.Max(peakLean, Math.Abs(lean[k]));
                }

                peakBrake = Math.Max(peakBrake, fb[k]);
                if (fw is not null)
                {
                    frontLock = Math.Min(frontLock, Slip(fw[k], speed[k]));
                }

                if (rw is not null && thr[k] > 15)
                {
                    rearSpin = Math.Max(rearSpin, Slip(rw[k], speed[k]));
                }

                if (matr is not null && matr[k] == 0)
                {
                    rearAir += LapResampler.Step;
                }
            }

            return (Speed: speed[gf], Lean: lean is null ? (double?)null : Math.Abs(lean[gf]), Brake: fb[gf], Throttle: thr[gf],
                Gear: gear?[gf], Peaks: new CrashPeaks(peakLean, peakBrake, frontLock, rearSpin, rearAir));
        }).ToList();

        double? Median(Func<(double Speed, double? Lean, double Brake, double Throttle, double? Gear, CrashPeaks Peaks), double?> of)
        {
            var values = each.Select(of).OfType<double>().Order().ToList();
            return values.Count == 0 ? null : values[values.Count / 2];
        }

        return new CleanLaps(Median(e => e.Speed), Median(e => e.Lean), Median(e => e.Brake), Median(e => e.Throttle),
            Median(e => e.Gear), laps.Count,
            new CleanPeaks(Median(e => e.Peaks.Lean), Median(e => e.Peaks.FrontBrake), Median(e => e.Peaks.FrontLock),
                Median(e => e.Peaks.RearSpin), Median(e => e.Peaks.RearAir)));
    }

    /// <summary>
    /// Values clearly beyond the clean laps, or beyond what is safe when there are none: a
    /// locked front, a spinning rear, a long stoppie, hard braking at a big lean, more lean,
    /// more speed or a lower gear than usual there.
    /// </summary>
    public static CrashFlags Flags(CrashInfo x, CleanLaps? clean)
    {
        // A clean value that could not be measured counts as zero, as the web viewer did
        var p = x.Peaks;
        var r = clean?.Peaks ?? new CleanPeaks(0, 0, 0, 0, 0);
        return new CrashFlags(
            FrontLock: p.FrontLock <= Math.Min(-15, (r.FrontLock ?? 0) - 10),
            RearSpin: p.RearSpin >= Math.Max(15, (r.RearSpin ?? 0) + 10),
            RearAir: p.RearAir >= Math.Max(20, (r.RearAir ?? 0) + 30),
            FrontBrake: p.FrontBrake >= Math.Max(2, (r.FrontBrake ?? 0) + 3) && p.Lean >= 30,
            Lean: clean is not null && p.Lean > (r.Lean ?? 0) + 5,
            Speed: clean is not null && clean.Speed > 0 && x.Speed > clean.Speed * 1.05,
            Gear: clean is not null && x.Gear > 0 && clean.Gear > 0 && x.Gear < clean.Gear);
    }

    // Wheel speed against road speed: + spinning, − locking. Meaningless below 20 km/h.
    private static double Slip(double wheel, double speed) => speed > 20 ? ((wheel * 3.6) - speed) / speed * 100 : 0;
}
