using GpbStats.Infrastructure.Files;

namespace GpbStats.Infrastructure.Tests;

public sealed class QuietWatcherTests : IDisposable
{
    private readonly string _path = Directory.CreateTempSubdirectory("gpbstats-watch-").FullName;

    public void Dispose() => Directory.Delete(_path, recursive: true);

    [Fact]
    public async Task A_burst_of_writes_is_reported_once_it_settles()
    {
        using var watcher = new QuietWatcher(_path, "*.*", subfolders: false, TimeSpan.FromSeconds(1));
        var changes = 0;
        watcher.Changed += (_, _) => Interlocked.Increment(ref changes);

        var file = Path.Combine(_path, "2026-12-04_10-00-00.csv");
        for (var i = 0; i < 10; i++)
        {
            await File.AppendAllTextAsync(file, $"{i}\n");
            await Task.Delay(20);
        }

        await Task.Delay(3000);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void A_missing_folder_is_not_an_error()
    {
        using var watcher = new QuietWatcher(Path.Combine(_path, "nope"), "*.*", subfolders: false, TimeSpan.FromMilliseconds(10));
    }
}
