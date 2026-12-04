using GpbStats.Core.Gpbstats;
using GpbStats.Core.Telemetry;

namespace GpbStats.Core.Sessions;

/// <summary>
/// One exit from the pits within an event (a gpbstats file, what the rider calls a session):
/// its telemetry and its timed laps.
/// </summary>
public sealed class Run
{
    /// <summary>Unique name: the event file name and the run number, "2026-12-03_12-11-17.jsonl#r1".</summary>
    public required string Name { get; init; }

    /// <summary>Event file name, shared by every run of the event.</summary>
    public required string Event { get; init; }

    public required int Number { get; init; }
    public required string Venue { get; init; }
    public required string Vehicle { get; init; }

    /// <summary>When the event started, as the plugin wrote it (local time, ISO 8601).</summary>
    public required string? EventStart { get; init; }

    /// <summary>When this run started, as the plugin wrote it (local time, ISO 8601).</summary>
    public required string? RunStart { get; init; }

    /// <summary>Session type, weather, temperatures and setup.</summary>
    public required RunConditions Conditions { get; init; }

    /// <summary>Samples per second, measured from the telemetry.</summary>
    public required int SampleRate { get; init; }

    /// <summary>
    /// Telemetry of the run. <see cref="Columns.Time"/> is on-track time pinned to the official
    /// lap and split times; <see cref="Columns.RawTime"/> keeps the recorded clock.
    /// </summary>
    public required TelemetryTable Telemetry { get; init; }

    public required IReadOnlyList<Lap> Laps { get; init; }

    /// <summary>The game's track centre line recorded with the event; empty if none.</summary>
    public IReadOnlyList<TrackSegment> Segments { get; init; } = [];
}
