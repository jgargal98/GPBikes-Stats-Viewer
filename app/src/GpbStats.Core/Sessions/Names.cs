namespace GpbStats.Core.Sessions;

/// <summary>Track and bike names as the app shows and matches them.</summary>
public static class Names
{
    /// <summary>
    /// A name without quotes (the built-in plugin's CSV reader dropped them, so both sources
    /// grouped together), or "?" when there is none.
    /// </summary>
    public static string Plain(string? name) => (string.IsNullOrEmpty(name) ? "?" : name).Replace("\"", "", StringComparison.Ordinal);
}
