using System.Collections.Concurrent;
using GpbStats.Core.Gpbstats;
using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;
using GpbStats.Core.Tracks;
using GpbStats.Infrastructure.Sessions;

namespace GpbStats.Infrastructure.Telemetry;

/// <summary>
/// Everything recorded on one track: its runs, laps resampled on its length, the track and
/// its model.
/// </summary>
public sealed class TrackTelemetry
{
    private readonly Dictionary<string, (RunLap Lap, ResampledLap Resampled)> _laps;

    internal TrackTelemetry(Track track, IReadOnlyList<RunLap> laps)
    {
        Track = track;
        Laps = laps;
        _laps = laps.ToDictionary(l => l.Lap.Id, l => (l, LapResampler.Resample(l.Run, l.Lap, track.Length)));
        Model = TrackModel.Build(_laps.Values.Select(l => (l.Lap.Run, l.Lap.Lap, l.Resampled)));
    }

    public Track Track { get; }

    /// <summary>Every timed lap, in the order of their runs.</summary>
    public IReadOnlyList<RunLap> Laps { get; }

    /// <summary>Centre line, width and surfaces; null if the track has no clean lap.</summary>
    public TrackModel? Model { get; }

    public ResampledLap? Resampled(string lapId) => _laps.TryGetValue(lapId, out var l) ? l.Resampled : null;

    /// <summary>Sectors of a lap that cannot set a best: cut, or off track (see <see cref="TrackModel"/>).</summary>
    public bool[] BadSectors(RunLap lap)
    {
        var resampled = _laps[lap.Lap.Id].Resampled;
        return TrackModel.BadSectors(lap.Lap, Model?.OffTrack(resampled), Track.SectorBoundaries);
    }
}

/// <summary>
/// Reads the full telemetry of a track's sessions when a track is opened, and keeps the last
/// few tracks in memory until their files change.
/// </summary>
public sealed class TelemetryStore(SessionFolder sessions)
{
    private const int TracksKept = 2;

    private readonly ConcurrentDictionary<string, (string Signature, TrackTelemetry Data, DateTime Used)> _cache = new();

    /// <summary>Tracks with at least one timed lap in a readable session, most recently ridden first.</summary>
    public IReadOnlyList<(string Venue, int Laps, string? LastRidden)> Tracks() =>
        sessions.List().Where(s => s.Supported && s.TimedLaps > 0)
            .GroupBy(s => s.Track)
            .Select(g => (g.Key, g.Sum(s => s.TimedLaps), g.Max(s => s.Start)))
            .OrderByDescending(t => t.Item3, StringComparer.Ordinal)
            .ToList();

    /// <summary>A track's telemetry, or null if no readable session has it.</summary>
    public TrackTelemetry? Load(string venue)
    {
        var files = sessions.List().Where(s => s.Supported && s.Track == venue).Select(s => s.EventName).Order(StringComparer.Ordinal).ToList();
        if (files.Count == 0)
        {
            return null;
        }

        // Re-read when any of the track's files was added, removed or rewritten
        var signature = string.Join('|', files.Select(f => $"{f}:{sessions.Stamp(f)}"));
        if (_cache.TryGetValue(venue, out var cached) && cached.Signature == signature)
        {
            _cache[venue] = cached with { Used = DateTime.UtcNow };
            return cached.Data;
        }

        var runs = files.SelectMany(f => GpbstatsReader.Read(f, sessions.ReadLog(f), sessions.ReadTelemetry(f)).Runs)
            .Where(r => r.Venue == venue).ToList();
        var laps = runs.SelectMany(r => r.Laps.Select(l => new RunLap(r, l))).ToList();
        var data = new TrackTelemetry(Track.Of(venue, runs), laps);

        _cache[venue] = (signature, data, DateTime.UtcNow);
        foreach (var old in _cache.OrderByDescending(c => c.Value.Used).Skip(TracksKept).ToList())
        {
            _cache.TryRemove(old.Key, out _);
        }

        return data;
    }
}
