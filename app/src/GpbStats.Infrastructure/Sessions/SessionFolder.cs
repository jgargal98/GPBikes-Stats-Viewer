using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using GpbStats.Core.Gpbstats;
using GpbStats.Core.Sessions;
using Microsoft.Extensions.Options;

namespace GpbStats.Infrastructure.Sessions;

/// <summary>Where the gpbstats plugin writes its sessions.</summary>
public sealed class SessionFolderOptions
{
    public const string Section = "Sessions";

    /// <summary>Defaults to the plugin's own default, Documents\PiBoSo\GP Bikes\gpbstats.</summary>
    public string Path { get; set; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PiBoSo", "GP Bikes", "gpbstats");
}

/// <summary>Sends files to the Recycle Bin, so a deletion can be undone.</summary>
public interface IRecycleBin
{
    void Send(string path);
}

/// <summary>The sessions in the plugin's folder: listing them and deleting them.</summary>
public sealed partial class SessionFolder(IOptions<SessionFolderOptions> options, IRecycleBin recycleBin)
{
    private const string LogExtension = ".jsonl";
    private const string TelemetryExtension = ".csv";

    // Logs are re-read only when they change: the plugin appends while the rider is on track
    private readonly ConcurrentDictionary<string, (DateTime Written, long Length, SessionSummary Summary)> _cache = new();

    public string Path => options.Value.Path;

    /// <summary>Every event that has both its files, newest first.</summary>
    public IReadOnlyList<SessionSummary> List()
    {
        if (!Directory.Exists(Path))
        {
            return [];
        }

        return Directory.EnumerateFiles(Path, "*" + LogExtension)
            .Where(log => File.Exists(TelemetryFileOf(log)))
            .Select(Summarise)
            .OrderByDescending(s => s.EventName, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Sends both files of an event to the Recycle Bin. Returns false if there is no such event.
    /// </summary>
    /// <exception cref="ArgumentException">The name is not a session file name.</exception>
    public bool Delete(string eventName)
    {
        // Only plain session names: anything else could point outside the folder
        if (!EventNamePattern().IsMatch(eventName))
        {
            throw new ArgumentException($"'{eventName}' is not a session name", nameof(eventName));
        }

        var log = System.IO.Path.Combine(Path, eventName);
        var telemetry = TelemetryFileOf(log);
        if (!File.Exists(log) && !File.Exists(telemetry))
        {
            return false;
        }

        foreach (var file in new[] { log, telemetry }.Where(File.Exists))
        {
            recycleBin.Send(file);
        }

        _cache.TryRemove(log, out _);
        return true;
    }

    private SessionSummary Summarise(string log)
    {
        var info = new FileInfo(log);
        if (_cache.TryGetValue(log, out var cached) && cached.Written == info.LastWriteTimeUtc && cached.Length == info.Length)
        {
            return cached.Summary;
        }

        var summary = SessionSummary.From(info.Name, EventLog.Parse(ReadShared(log)));
        _cache[log] = (info.LastWriteTimeUtc, info.Length, summary);
        return summary;
    }

    /// <summary>Reads a file the plugin may still have open for writing.</summary>
    internal static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string TelemetryFileOf(string log) => System.IO.Path.ChangeExtension(log, TelemetryExtension);

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}_\d{2}-\d{2}-\d{2}\.jsonl$")]
    private static partial Regex EventNamePattern();
}
