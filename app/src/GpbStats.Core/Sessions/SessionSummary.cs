using GpbStats.Core.Gpbstats;

namespace GpbStats.Core.Sessions;

/// <summary>
/// What the session list shows for one event file, read from its log alone: the telemetry
/// is only read when a lap is opened.
/// </summary>
/// <param name="EventName">Log file name, which identifies the event.</param>
/// <param name="Start">When the event started (local time, ISO 8601).</param>
/// <param name="Supported">The plugin version is one the app reads (docs/adr/0008).</param>
/// <param name="BestLap">Fastest valid timed lap, seconds, or null if there is none.</param>
public sealed record SessionSummary(
    string EventName,
    string Track,
    string Bike,
    string? Start,
    string? Plugin,
    bool Supported,
    int Runs,
    int TimedLaps,
    double? BestLap,
    int Crashes)
{
    public static SessionSummary From(string eventName, EventLog log)
    {
        var timed = log.Timing.OfType<LapCompleted>().Where(l => l.TimeMs > 0).ToList();
        var valid = timed.Where(l => !l.Invalid).Select(l => l.TimeMs / 1000.0).ToList();
        var header = log.Header;
        return new SessionSummary(
            eventName,
            Names.Plain(header?.Track),
            Names.Plain(header?.Bike),
            header?.At,
            header?.Plugin,
            header?.Plugin is { } plugin && GpbstatsReader.SupportedPlugins.Contains(plugin),
            log.Runs.Count,
            timed.Count,
            valid.Count > 0 ? valid.Min() : null,
            log.Crashes.Count);
    }
}
