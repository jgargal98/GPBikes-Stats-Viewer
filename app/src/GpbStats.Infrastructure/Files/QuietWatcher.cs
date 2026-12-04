namespace GpbStats.Infrastructure.Files;

/// <summary>
/// Raises <see cref="Changed"/> once a folder has been quiet for a moment after a change.
/// The game and the plugin write many times a second, so changes are gathered instead of
/// reported one by one.
/// </summary>
public class QuietWatcher : IDisposable
{
    private readonly FileSystemWatcher? _watcher;
    private readonly Timer _quiet;
    private readonly TimeSpan _quietTime;

    /// <param name="path">Folder to watch; if it does not exist nothing is reported.</param>
    /// <param name="filter">File name pattern, e.g. "*.ini".</param>
    /// <param name="subfolders">Watch the folders inside it too.</param>
    public QuietWatcher(string path, string filter, bool subfolders, TimeSpan quietTime)
    {
        _quietTime = quietTime;
        _quiet = new Timer(_ => Changed?.Invoke(this, EventArgs.Empty));
        if (!Directory.Exists(path))
        {
            return;
        }

        _watcher = new FileSystemWatcher(path, filter)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            IncludeSubdirectories = subfolders,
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
        GC.SuppressFinalize(this);
    }

    /// <summary>Records a change: each one restarts the wait, so a burst ends in a single notification.</summary>
    internal void Touch() => _quiet.Change(_quietTime, Timeout.InfiniteTimeSpan);

    private void OnChange(object sender, FileSystemEventArgs e) => Touch();
}
