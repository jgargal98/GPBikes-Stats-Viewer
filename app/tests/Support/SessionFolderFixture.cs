using System.IO.Compression;

namespace GpbStats.Tests.Support;

/// <summary>
/// A temporary sessions folder holding the reference sessions (reference/fixtures),
/// unpacked as the plugin writes them. Deleted when disposed.
/// </summary>
public sealed class SessionFolderFixture : IDisposable
{
    public SessionFolderFixture()
    {
        Path = Directory.CreateTempSubdirectory("gpbstats-").FullName;
        foreach (var gz in Directory.GetFiles(System.IO.Path.Combine(ReferenceFolder(), "fixtures", "gpbstats"), "*.gz"))
        {
            using var source = new GZipStream(File.OpenRead(gz), CompressionMode.Decompress);
            using var target = File.Create(System.IO.Path.Combine(Path, System.IO.Path.GetFileNameWithoutExtension(gz)));
            source.CopyTo(target);
        }
    }

    public string Path { get; }

    public IEnumerable<string> FileNames => Directory.GetFiles(Path).Select(System.IO.Path.GetFileName)!;

    public void Dispose() => Directory.Delete(Path, recursive: true);

    private static string ReferenceFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = System.IO.Path.Combine(dir.FullName, "reference");
            if (Directory.Exists(System.IO.Path.Combine(candidate, "fixtures")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("reference/ not found above the test output folder");
    }
}

/// <summary>Records what would have gone to the Recycle Bin, and deletes it.</summary>
public sealed class FakeRecycleBin : GpbStats.Infrastructure.Sessions.IRecycleBin
{
    public List<string> Sent { get; } = [];

    public void Send(string path)
    {
        Sent.Add(System.IO.Path.GetFileName(path));
        File.Delete(path);
    }
}
