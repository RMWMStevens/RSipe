using System.Xml.Linq;

namespace RSipe.App.Tests;

/// <summary>
/// Every resource file under <c>src/</c> has a Dutch and an English version with the same keys.
/// Without this test, a key that is missing from the Dutch file quietly shows the English text.
/// </summary>
public sealed class ResourceFileTests
{
    private const string Extension = ".resx";
    private const string DutchExtension = ".nl.resx";

    [Fact]
    public void ResourceFiles_EachHasItsPartnerWithTheSameKeys()
    {
        var root = RepositoryRoot();
        var files = Directory.EnumerateFiles(Path.Combine(root, "src"), "*" + Extension, SearchOption.AllDirectories).ToList();

        var problems = files.SelectMany(file => Problems(root, file)).ToList();

        Assert.NotEmpty(files);
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    // Each file reports the keys its partner lacks, so a key missing from either side shows once.
    private static IEnumerable<string> Problems(string root, string file)
    {
        var partner = file.EndsWith(DutchExtension, StringComparison.OrdinalIgnoreCase)
            ? file[..^DutchExtension.Length] + Extension
            : file[..^Extension.Length] + DutchExtension;

        if (!File.Exists(partner))
        {
            yield return $"{Relative(root, file)} has no {Relative(root, partner)}";
            yield break;
        }

        var partnerKeys = Keys(partner);
        foreach (var key in Keys(file).Where(key => !partnerKeys.Contains(key)))
            yield return $"{Relative(root, partner)} is missing the key {key}, which {Relative(root, file)} has";
    }

    private static HashSet<string> Keys(string file) =>
        XDocument.Load(file).Root!.Elements("data")
            .Select(data => (string)data.Attribute("name")!)
            .ToHashSet(StringComparer.Ordinal);

    private static string Relative(string root, string file) =>
        Path.GetRelativePath(root, file).Replace('\\', '/');

    // The test runs from its build output, so the sources are found by walking up to the solution.
    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "RSipe.slnx")))
                return folder.FullName;
        }

        throw new InvalidOperationException($"No RSipe.slnx found above {AppContext.BaseDirectory}.");
    }
}
