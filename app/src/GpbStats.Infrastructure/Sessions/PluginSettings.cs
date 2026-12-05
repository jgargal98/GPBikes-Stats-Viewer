using System.Text.RegularExpressions;

namespace GpbStats.Infrastructure.Sessions;

/// <summary>The gpbstats plugin's own settings file, plugins\gpbstats.ini in the game folder.</summary>
public static partial class PluginSettings
{
    /// <summary>
    /// The folder the plugin writes its sessions to when its settings name one
    /// (<c>output_folder</c>), or null when they do not, it is empty, or there is no game
    /// folder or settings file.
    /// </summary>
    /// <param name="gameFolder">The GP Bikes installation folder, the one holding "plugins".</param>
    public static string? OutputFolder(string? gameFolder)
    {
        var path = gameFolder is null ? null : Path.Combine(gameFolder, "plugins", "gpbstats.ini");
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        var value = File.ReadLines(path).Select(l => OutputFolderLine().Match(l)).FirstOrDefault(m => m.Success)?.Groups[1].Value;
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>
    /// The game folder when the app sits in a folder of its own inside it (GP Bikes\gpbstats-app),
    /// as the plugin's settings file is then found next to it; otherwise null.
    /// </summary>
    public static string? GameFolderAround(string appFolder)
    {
        var parent = Directory.GetParent(appFolder)?.FullName;
        return parent is not null && Directory.Exists(Path.Combine(parent, "plugins")) ? parent : null;
    }

    [GeneratedRegex(@"^\s*output_folder\s*=\s*(.*?)\s*$")]
    private static partial Regex OutputFolderLine();
}
