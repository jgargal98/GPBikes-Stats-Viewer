namespace GpbStats.Tests.Support;

/// <summary>Folders of the repository the tests read from.</summary>
public static class ReferencePaths
{
    /// <summary>reference/: fixtures and expected results (reference/README.md).</summary>
    public static string Reference { get; } = Path.Combine(RepositoryRoot, "reference");

    /// <summary>The repository root, found above the test output folder.</summary>
    public static string RepositoryRoot
    {
        get
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "reference", "fixtures")) && Directory.Exists(Path.Combine(dir.FullName, "web")))
                {
                    return dir.FullName;
                }
            }

            throw new DirectoryNotFoundException("Repository root not found above the test output folder");
        }
    }
}
