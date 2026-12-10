using RSipe.App.Photos;

namespace RSipe.App.Tests;

// The files on disk and the sweep that clears them, with fake times.
public sealed class PhotoFilesTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"rsipe-test-photos-{Guid.NewGuid():N}");
    private readonly PhotoFiles _files;

    public PhotoFilesTests() => _files = new PhotoFiles(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string[] Names() => [.. Directory.GetFiles(_folder).Select(Path.GetFileName).Order()!];

    private async Task WriteAsync(string name) => await _files.WriteAsync(name, new byte[] { 1, 2, 3 }, new byte[] { 4, 5 }, Token);

    [Fact]
    public async Task Write_StoresBothVersions_WithNoTemporaryFileLeft()
    {
        await WriteAsync("abc");

        Assert.Equal(["abc-small.jpg", "abc.jpg"], Names());
        await using var large = _files.OpenRead("abc", small: false)!;
        Assert.Equal(3, large.Length);
        await using var small = _files.OpenRead("abc", small: true)!;
        Assert.Equal(2, small.Length);
        Assert.Null(_files.OpenRead("other", small: false));
    }

    [Fact]
    public async Task Write_WhenTheSecondVersionFails_LeavesNoFileOfThatName()
    {
        // A folder where the small version's temporary file must go makes its write fail.
        Directory.CreateDirectory(Path.Combine(_folder, "abc-small.jpg.tmp"));

        // Windows says UnauthorizedAccessException for a folder, Linux IOException.
        await Assert.ThrowsAnyAsync<Exception>(() => WriteAsync("abc"));

        Assert.False(File.Exists(Path.Combine(_folder, "abc.jpg")));
    }

    [Fact]
    public async Task Sweep_ReferencedPhoto_Stays_AtAnyAge()
    {
        await WriteAsync("abc");
        var referenced = new HashSet<string> { "abc" };

        Assert.Equal(0, _files.Sweep(referenced, Now));
        Assert.Equal(0, _files.Sweep(referenced, Now.AddDays(400)));

        Assert.Equal(["abc-small.jpg", "abc.jpg"], Names());
    }

    [Fact]
    public async Task Sweep_UnnamedPhoto_IsMarkedAtFirstSight_AndDeleted30DaysLater()
    {
        await WriteAsync("abc");
        // The files are old already: the 30 days count from the first sweep that sees the photo unnamed.
        File.SetLastWriteTimeUtc(Path.Combine(_folder, "abc.jpg"), Now.UtcDateTime.AddDays(-200));

        Assert.Equal(0, _files.Sweep(None, Now));
        Assert.Equal(["abc-small.jpg", "abc.jpg", "abc.orphan"], Names());

        Assert.Equal(0, _files.Sweep(None, Now.AddDays(29).AddHours(23)));
        Assert.Equal(["abc-small.jpg", "abc.jpg", "abc.orphan"], Names());

        Assert.Equal(1, _files.Sweep(None, Now.AddDays(30)));
        Assert.Empty(Names());
    }

    [Fact]
    public async Task Sweep_PhotoThatARowNamesAgain_LosesItsMarker()
    {
        await WriteAsync("abc");
        _files.Sweep(None, Now);

        _files.Sweep(new HashSet<string> { "abc" }, Now.AddDays(10));
        _files.Sweep(None, Now.AddDays(11));

        // The count starts again at the new first sight.
        Assert.Equal(0, _files.Sweep(None, Now.AddDays(40)));
        Assert.Equal(1, _files.Sweep(None, Now.AddDays(41)));
    }

    [Fact]
    public async Task Sweep_OnlyDeletesThePhotosNobodyNames()
    {
        await WriteAsync("keep");
        await WriteAsync("drop");
        var referenced = new HashSet<string> { "keep" };
        _files.Sweep(referenced, Now);

        Assert.Equal(1, _files.Sweep(referenced, Now.AddDays(31)));

        Assert.Equal(["keep-small.jpg", "keep.jpg"], Names());
    }

    [Fact]
    public async Task Sweep_DeletesOldTemporaryFiles_AndMarkersWithoutPhotos()
    {
        await WriteAsync("abc");
        await File.WriteAllBytesAsync(Path.Combine(_folder, "old.jpg.tmp"), [1], Token);
        await File.WriteAllBytesAsync(Path.Combine(_folder, "new.jpg.tmp"), [1], Token);
        await File.WriteAllBytesAsync(Path.Combine(_folder, "gone.orphan"), [], Token);
        File.SetLastWriteTimeUtc(Path.Combine(_folder, "old.jpg.tmp"), Now.UtcDateTime.AddDays(-2));
        File.SetLastWriteTimeUtc(Path.Combine(_folder, "new.jpg.tmp"), Now.UtcDateTime.AddHours(-1));

        _files.Sweep(new HashSet<string> { "abc" }, Now);

        Assert.Equal(["abc-small.jpg", "abc.jpg", "new.jpg.tmp"], Names());
    }

    [Fact]
    public void Sweep_WithoutAFolder_DoesNothing()
    {
        Assert.Equal(0, _files.Sweep(None, Now));
    }

    [Fact]
    public void NewName_IsA22CharacterBase64UrlName_NotRepeated()
    {
        var names = Enumerable.Range(0, 50).Select(_ => PhotoFiles.NewName()).ToArray();

        Assert.All(names, name => Assert.True(RSipe.Lib.Photos.PhotoPaths.HasNameShape(name)));
        Assert.Equal(50, names.Distinct().Count());
    }
}
