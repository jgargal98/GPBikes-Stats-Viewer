using Microsoft.Extensions.Options;

namespace GpbStats.Infrastructure.Sessions;

/// <summary>
/// Raises <see cref="Changed"/> once the session folder has been quiet for a moment after a
/// change. The plugin writes many times a second while the rider is on track, so changes
/// are gathered instead of reported one by one.
/// </summary>
public sealed class SessionFolderWatcher : IDisposable
{
    private readonly FileSystemWatcher? _watcher;
    private readonly Timer _quiet;
    private readonly TimeSpan _quietTime;

    public SessionFolderWatcher(IOptions<SessionFolderOptions> options)
        : this(options.Value.Path, TimeSpan.FromSeconds(1))
    {
    }

    internal SessionFolderWatcher(string path, TimeSpan quietTime)
    {
        _quietTime = quietTime;
        _quiet = new Timer(_ => Changed?.Invoke(this, EventArgs.Empty));
        if (!Directory.Exists(path))
        {
            return;
        }

        _watcher = new FileSystemWatcher(path)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = true,
        };
        _watcher.Created += OnChange;
        _watcher.Changed += OnChange;
        _watcher.Deleted += OnChange;
        _watcher.Renamed += OnChange;
    }

    /// <summary>Raised on a thread-pool thread.</summary>
    public event EventHandler? Changed;

    public void Dispose()
    {
        _watcher?.Dispose();
        _quiet.Dispose();
    }

    // Each change restarts the wait, so a burst of writes ends in a single notification
    private void OnChange(object sender, FileSystemEventArgs e) => _quiet.Change(_quietTime, Timeout.InfiniteTimeSpan);
}
