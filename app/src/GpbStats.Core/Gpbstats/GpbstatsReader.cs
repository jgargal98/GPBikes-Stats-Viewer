using GpbStats.Core.Sessions;
using GpbStats.Core.Telemetry;

namespace GpbStats.Core.Gpbstats;

/// <summary>The runs of an event, or why the event was skipped.</summary>
public sealed record ReadResult(IReadOnlyList<Run> Runs, string? SkippedBecause)
{
    public static ReadResult Skipped(string reason) => new([], reason);
}

/// <summary>
/// Reads a gpbstats event (its JSON Lines log and its CSV) into runs with timed laps.
/// Only the plugin versions in <see cref="SupportedPlugins"/> are read (docs/adr/0008).
/// </summary>
public static class GpbstatsReader
{
    public static readonly IReadOnlySet<string> SupportedPlugins = new HashSet<string> { "gpbstats 1.0", "gpbstats 1.1" };

    /// <param name="eventName">File name of the log, which names the event.</param>
    /// <param name="eventLog">Contents of the .jsonl file.</param>
    /// <param name="csv">Contents of the .csv file.</param>
    public static ReadResult Read(string eventName, string eventLog, string csv)
    {
        var log = EventLog.Parse(eventLog);
        if (log.Header is not { } header)
        {
            return ReadResult.Skipped("no event header");
        }

        if (header.Plugin is null || !SupportedPlugins.Contains(header.Plugin))
        {
            return ReadResult.Skipped($"unsupported plugin version '{header.Plugin ?? "none"}'");
        }

        var (columns, rows) = TelemetryTable.ParseCsv(csv);
        var runColumn = IndexOf(columns, Columns.Run);
        if (runColumn < 0 || IndexOf(columns, Columns.Distance) < 0)
        {
            return ReadResult.Skipped("the CSV has no Run or Distance column");
        }

        List<Run> runs = [];
        foreach (var start in log.Runs)
        {
            var samples = rows.Where(r => r[runColumn] == start.Number).ToList();
            // A run needs two samples to have a clock at all
            if (samples.Count >= 2)
            {
                runs.Add(RunBuilder.Build(eventName, log, header, start, columns, samples));
            }
        }

        return new ReadResult(runs, null);
    }

    private static int IndexOf(IReadOnlyList<string> columns, string name)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i] == name)
            {
                return i;
            }
        }

        return -1;
    }
}
