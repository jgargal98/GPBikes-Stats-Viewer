using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GpbStats.Core.Gpbstats;
using GpbStats.Core.Sessions;

namespace GpbStats.Core.Tests.Reference;

/// <summary>
/// The fixtures and expected results in reference/ (see reference/README.md), read once for
/// all the reference tests.
/// </summary>
public sealed class ReferenceData
{
    public ReferenceData()
    {
        Root = FindReferenceFolder();
        Runs = ReadRuns();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        RecordsIniText = Encoding.GetEncoding(1252).GetString(File.ReadAllBytes(Path.Combine(Root, "fixtures", "records.ini")));
    }

    public string Root { get; }

    /// <summary>Every run of the fixtures, in the order the web viewer lists them.</summary>
    public IReadOnlyList<Run> Runs { get; }

    /// <summary>records.ini decoded as the game wrote it, in Windows-1252.</summary>
    public string RecordsIniText { get; }

    public JsonElement Expected(string file)
    {
        var path = Path.Combine(Root, "expected", file);
        using Stream raw = File.OpenRead(path);
        using var stream = file.EndsWith(".gz", StringComparison.Ordinal) ? new GZipStream(raw, CompressionMode.Decompress) : raw;
        using var doc = JsonDocument.Parse(stream);
        return doc.RootElement.Clone();
    }

    private List<Run> ReadRuns()
    {
        // Newest event first, as update_records.ps1 hands them to the page
        var logs = Directory.GetFiles(Path.Combine(Root, "fixtures", "gpbstats"), "*.jsonl.gz").OrderDescending(StringComparer.Ordinal);
        List<Run> runs = [];
        foreach (var log in logs)
        {
            var csv = log[..^".jsonl.gz".Length] + ".csv.gz";
            if (File.Exists(csv))
            {
                var name = Path.GetFileName(log)[..^".gz".Length];
                runs.AddRange(GpbstatsReader.Read(name, ReadGzip(log), ReadGzip(csv)).Runs);
            }
        }

        return runs;
    }

    private static string ReadGzip(string path)
    {
        using var gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static string FindReferenceFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "reference", "expected");
            if (Directory.Exists(candidate))
            {
                return Path.Combine(dir.FullName, "reference");
            }
        }

        throw new DirectoryNotFoundException("reference/ not found above the test output folder");
    }
}

[CollectionDefinition(Name)]
public sealed class ReferenceGroup : ICollectionFixture<ReferenceData>
{
    public const string Name = "Reference";
}
