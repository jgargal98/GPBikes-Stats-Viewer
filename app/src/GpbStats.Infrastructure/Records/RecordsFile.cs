using System.Text;
using GpbStats.Core.Records;
using Microsoft.Extensions.Options;

namespace GpbStats.Infrastructure.Records;

/// <summary>Where the game keeps records.ini.</summary>
public sealed class RecordsOptions
{
    public const string Section = "Records";

    /// <summary>The game's profiles folder, searched when <see cref="File"/> is not set.</summary>
    public string ProfilesFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PiBoSo", "GP Bikes", "profiles");

    /// <summary>A specific records.ini; empty means the most recently written one under the profiles.</summary>
    public string? File { get; set; }
}

/// <summary>The bests in the game's records.ini, read again only when the file changes.</summary>
public sealed class RecordsFile(IOptions<RecordsOptions> options)
{
    private const string FileName = "records.ini";
    private static readonly Encoding GameEncoding;

    private (string Path, DateTime Written, IReadOnlyList<PersonalBest> Bests)? _cache;
    private readonly Lock _lock = new();

    static RecordsFile()
    {
        // The game writes the file in the Windows ANSI code page
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        GameEncoding = Encoding.GetEncoding(1252);
    }

    /// <summary>The file in use: the configured one, or with several profiles the one played last.</summary>
    public string? Locate()
    {
        var configured = options.Value.File;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return System.IO.File.Exists(configured) ? configured : null;
        }

        var profiles = options.Value.ProfilesFolder;
        return Directory.Exists(profiles)
            ? Directory.EnumerateFiles(profiles, FileName, SearchOption.AllDirectories)
                .MaxBy(System.IO.File.GetLastWriteTimeUtc)
            : null;
    }

    /// <summary>The bests and the file they come from; none if there is no file yet.</summary>
    public (string? Path, IReadOnlyList<PersonalBest> Bests) Read()
    {
        var path = Locate();
        if (path is null)
        {
            return (null, []);
        }

        var written = System.IO.File.GetLastWriteTimeUtc(path);
        lock (_lock)
        {
            if (_cache is { } c && c.Path == path && c.Written == written)
            {
                return (path, c.Bests);
            }

            var bests = RecordsIni.Parse(GameEncoding.GetString(System.IO.File.ReadAllBytes(path)));
            _cache = (path, written, bests);
            return (path, bests);
        }
    }
}
