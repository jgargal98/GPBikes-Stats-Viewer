using GpbStats.Core.Sessions;
using GpbStats.Core.Telemetry;

namespace GpbStats.Core.Laps;

/// <summary>A stretch of track a lap skipped: track position leapt from one distance to another.</summary>
public sealed record TrackJump(double From, double To);

/// <summary>A lap sampled at fixed steps of track distance, so laps line up by position.</summary>
public sealed class ResampledLap
{
    /// <summary>Track length the lap was resampled on; point g is at g × <see cref="LapResampler.Step"/> metres.</summary>
    public required double TrackLength { get; init; }

    /// <summary>Time from the lap start at each point, seconds.</summary>
    public required double[] Time { get; init; }

    /// <summary>Every channel the run recorded, by <see cref="Channel.Key"/>.</summary>
    public required IReadOnlyDictionary<string, double[]> Channels { get; init; }

    public required IReadOnlyList<TrackJump> Jumps { get; init; }

    public int Points => Time.Length;
}

/// <summary>Resamples laps on track distance.</summary>
public static class LapResampler
{
    /// <summary>Metres between resampled points.</summary>
    public const double Step = 2;

    // Only a drop this big near the end of a lap is the finish line; smaller ones are crash resets
    private const double FinishLineDrop = 500;

    public static ResampledLap Resample(Run run, Lap lap, double trackLength)
    {
        var telemetry = run.Telemetry;
        double[] time = telemetry[Columns.Time], distance = telemetry[Columns.Distance], speed = telemetry[Columns.Speed];
        var (positions, samples, jumps) = ForwardProgress(lap, trackLength, time, distance, speed);

        var points = (int)Math.Floor(trackLength / Step) + 1;
        var lapTime = new double[points];
        var channels = Channels.All.Where(c => telemetry.TryGet(c.Column, out _))
            .ToDictionary(c => c.Key, _ => new double[points]);

        var j = 0;
        for (var g = 0; g < points; g++)
        {
            var d = g * Step;
            while (j < positions.Count - 2 && positions[j + 1] < d)
            {
                j++;
            }

            // Neighbouring samples and how far between them this point lies
            var d0 = positions[j];
            var d1 = j + 1 < positions.Count ? positions[j + 1] : d0;
            var f = d1 > d0 ? Math.Min(1, Math.Max(0, (d - d0) / (d1 - d0))) : 0;
            var i0 = samples[j];
            var i1 = j + 1 < samples.Count ? samples[j + 1] : i0;

            lapTime[g] = time[i0] + ((time[i1] - time[i0]) * f) - lap.Start;
            foreach (var c in Channels.All)
            {
                if (channels.TryGetValue(c.Key, out var values))
                {
                    var a = telemetry[c.Column];
                    values[g] = c.Stepped ? (f < 0.5 ? a[i0] : a[i1]) : a[i0] + ((a[i1] - a[i0]) * f);
                }
            }
        }

        return new ResampledLap { TrackLength = trackLength, Time = lapTime, Channels = channels, Jumps = jumps };
    }

    /// <summary>
    /// The samples of the lap where track distance moves forward (it pauses after a crash
    /// reset and wraps at the line), with the stretches where it leapt ahead.
    /// </summary>
    private static (List<double> Positions, List<int> Samples, List<TrackJump> Jumps) ForwardProgress(
        Lap lap, double trackLength, double[] time, double[] distance, double[] speed)
    {
        List<double> positions = [];
        List<int> samples = [];
        List<TrackJump> jumps = [];
        double last = -1;
        var lastIndex = -1;

        for (var i = lap.StartIndex; i <= lap.EndIndex && i < time.Length; i++)
        {
            var d = distance[i];
            var wrap = i >= lap.EndIndex - 1 && last > trackLength * 0.9 && d < last - FinishLineDrop;
            if (wrap)
            {
                d = trackLength;
            }

            if (d < last)
            {
                continue;
            }

            // Position leaping ahead faster than the bike can move means the track was cut
            if (!wrap && lastIndex >= 0)
            {
                var dt = time[i] - time[lastIndex];
                var v = Math.Max(speed[i], speed[lastIndex]) / 3.6;
                if (d - last > (v * dt * 1.5) + 40)
                {
                    jumps.Add(new TrackJump(last, d));
                }
            }

            positions.Add(d);
            samples.Add(i);
            last = d;
            lastIndex = i;
        }

        return (positions, samples, jumps);
    }
}
