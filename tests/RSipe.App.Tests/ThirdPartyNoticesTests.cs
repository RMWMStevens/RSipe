using System.Text.Json;
using RSipe.App.Tests.Support;
using RSipe.Lib.Licences;

namespace RSipe.App.Tests;

public sealed class ThirdPartyNoticesTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string FilePath => Path.Combine(Repository.Root(), "THIRD-PARTY-NOTICES.md");

    [Fact]
    public void File_ForEveryLockedPackage_HasARow()
    {
        var notices = File.ReadAllText(FilePath);
        var missing = LockedPackages().Where(name => !notices.Contains($"| `{name}` |", StringComparison.Ordinal)).ToArray();

        Assert.True(
            missing.Length == 0,
            $"Add a row to THIRD-PARTY-NOTICES.md for each of these, with the licence its .nuspec names: {string.Join(", ", missing)}");
    }

    [Theory]
    [InlineData("Copyright (c) .NET Foundation and Contributors")]
    [InlineData("License notice for ASP.NET")]
    [InlineData("Apache License")]
    [InlineData("Copyright (c) 2023 Ze-Zheng Wu")]
    [InlineData("Copyright (C) 2022 gitlost")]
    [InlineData("Bjoern Hoehrmann")]
    [InlineData("Copyright (c) 2010-2014 Emscripten authors")]
    [InlineData("Copyright © 2005-2020 Rich Felker")]
    [InlineData("NEVO-online version 2025/9.0")]
    [InlineData("Portie-online versie 2026/2.1")]
    [InlineData("Open Database License")]
    [InlineData("FoodData Central")]
    public void File_HoldsTheNotice(string notice) =>
        Assert.Contains(notice, File.ReadAllText(FilePath), StringComparison.Ordinal);

    [Fact]
    public async Task Get_ReturnsTheFileAsPlainText()
    {
        var response = await factory.CreateClient().GetAsync(new Uri(ThirdPartyNoticesPaths.Page, UriKind.Relative), Token);
        var body = await response.Content.ReadAsStringAsync(Token);

        response.EnsureSuccessStatusCode();
        Assert.Equal("text/plain; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        Assert.Equal(await File.ReadAllTextAsync(FilePath, Token), body);
    }

    private static IEnumerable<string> LockedPackages()
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateDirectories(Path.Combine(Repository.Root(), "src")).Select(project => Path.Combine(project, "packages.lock.json")))
        {
            using var lockFile = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var package in lockFile.RootElement.GetProperty("dependencies").EnumerateObject().SelectMany(target => target.Value.EnumerateObject()))
            {
                if (package.Value.GetProperty("type").GetString() != "Project")
                {
                    names.Add(package.Name);
                }
            }
        }

        Assert.NotEmpty(names);
        return names;
    }
}
