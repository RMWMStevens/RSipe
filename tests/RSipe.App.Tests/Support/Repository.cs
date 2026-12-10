namespace RSipe.App.Tests.Support;

/// <summary>Where the repository's sources are, for tests that read them.</summary>
internal static class Repository
{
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
