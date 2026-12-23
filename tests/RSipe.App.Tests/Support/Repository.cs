namespace RSipe.App.Tests.Support;

/// <summary>Where the repository's sources are, for tests that read them.</summary>
internal static class Repository
{
    private static readonly string[] BuildFolders = ["bin", "obj"];

    /// <summary>
    /// Returns the <c>.cs</c> and <c>.razor</c> files under <paramref name="folders"/>, without build output, as paths
    /// relative to <see cref="Root"/> with forward slashes.
    /// </summary>
    public static IEnumerable<string> SourceFiles(params string[] folders)
    {
        var root = Root();
        return folders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.*", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".razor", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(file => !file.Split('/').Any(BuildFolders.Contains));
    }

    /// <summary>Returns the repository folder. A test runs from its build output, so this walks up to the solution.</summary>
    public static string Root()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "RSipe.slnx")))
                return folder.FullName;
        }

        throw new InvalidOperationException($"No RSipe.slnx found above {AppContext.BaseDirectory}.");
    }
}
