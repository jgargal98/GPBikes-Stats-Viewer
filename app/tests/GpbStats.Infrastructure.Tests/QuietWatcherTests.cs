using GpbStats.Infrastructure.Files;

namespace GpbStats.Infrastructure.Tests;

public sealed class QuietWatcherTests : IDisposable
{
    private readonly string _path = Directory.CreateTempSubdirectory("gpbstats-watch-").FullName;

    public void Dispose() => Directory.Delete(_path, recursive: true);

    [Fact]
    public async Task A_burst_of_changes_is_reported_once_it_settles()
    {
        using var watcher = new QuietWatcher(Path.Combine(_path, "nope"), "*.*", subfolders: false, TimeSpan.FromMilliseconds(300));
        var changes = 0;
        watcher.Changed += (_, _) => Interlocked.Increment(ref changes);

        for (var i = 0; i < 10; i++)
        {
            watcher.Touch();
        }

        await Task.Delay(1000);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Writing_a_file_in_the_folder_is_reported()
    {
        using var watcher = new QuietWatcher(_path, "*.*", subfolders: false, TimeSpan.FromMilliseconds(200));
        var reported = new TaskCompletionSource();
        watcher.Changed += (_, _) => reported.TrySetResult();

        await File.WriteAllTextAsync(Path.Combine(_path, "2026-12-04_10-00-00.csv"), "1\n");

        Assert.Same(reported.Task, await Task.WhenAny(reported.Task, Task.Delay(TimeSpan.FromSeconds(10))));
    }

    [Fact]
    public void A_missing_folder_is_not_an_error()
    {
        using var watcher = new QuietWatcher(Path.Combine(_path, "nope"), "*.*", subfolders: false, TimeSpan.FromMilliseconds(10));
    }
}
