using System.Collections.Concurrent;
using GpbStats.Core.Gpbstats;
using GpbStats.Core.Laps;
using GpbStats.Core.Sessions;
using GpbStats.Core.Tracks;
using GpbStats.Infrastructure.Sessions;

namespace GpbStats.Infrastructure.Telemetry;

/// <summary>
/// Everything recorded on one track: its laps resampled on its length, the track and its
/// model. Judging the laps depends on the rider's choices, so it is done on request (<see cref="Judge"/>).
/// </summary>
public sealed class TrackTelemetry
{
    internal TrackTelemetry(Track track, IReadOnlyList<RunLap> laps)
    {
        Track = track;
        // The order of the lap pickers: newest session first, then runs and laps as ridden
        Laps = laps.OrderByDescending(l => l.Run.Event, StringComparer.Ordinal)
            .ThenBy(l => l.Run.Number)
            .ThenBy(l => l.Lap.Number)
            .Select(l => new RiddenLap(l.Run, l.Lap, LapResampler.Resample(l.Run, l.Lap, track.Length)))
            .ToList();
        Model = TrackModel.Build(Laps.Select(l => (l.Run, l.Lap, l.Resampled)));
    }

    public Track Track { get; }

    /// <summary>Every timed lap, newest session first, then runs and laps as ridden.</summary>
    public IReadOnlyList<RiddenLap> Laps { get; }

    /// <summary>Centre line, width and surfaces; null if the track has no clean lap.</summary>
    public TrackModel? Model { get; }

    /// <summary>The laps judged with the rider's choices, split into the track's sectors.</summary>
    /// <param name="equalSectors">Equal-length sectors to use where the game recorded no splits.</param>
    public TrackLaps Judge(LapChoices choices, int equalSectors = Track.FallbackSectors) =>
        new(Track, Laps, Model, choices, Track.Boundaries(equalSectors));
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
