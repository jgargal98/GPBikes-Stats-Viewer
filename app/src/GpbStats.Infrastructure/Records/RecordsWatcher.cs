using GpbStats.Infrastructure.Files;
using Microsoft.Extensions.Options;

namespace GpbStats.Infrastructure.Records;

/// <summary>Reports when the game writes records.ini (a new best), in any profile.</summary>
public sealed class RecordsWatcher(IOptions<RecordsOptions> options)
    : QuietWatcher(WatchedFolder(options.Value), "*.ini", subfolders: true, TimeSpan.FromSeconds(1))
{
    private static string WatchedFolder(RecordsOptions o) =>
        string.IsNullOrWhiteSpace(o.File) ? o.ProfilesFolder : Path.GetDirectoryName(o.File) ?? o.ProfilesFolder;
}
