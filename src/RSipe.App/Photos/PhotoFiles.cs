using System.Buffers.Text;
using System.Security.Cryptography;

namespace RSipe.App.Photos;

/// <summary>
/// The photo files on the server's disk: for each photo a large and a small JPEG, named with the
/// photo's random name. A file is written under a temporary name and then moved into place, so a
/// reader never meets a half-written file. The folder is inside the app's data folder, the one place
/// its sandbox lets it write.
/// </summary>
/// <remarks>
/// Nothing deletes a file when its photo is replaced or removed, or its recipe is deleted: a copy of
/// the database from the last 30 days may still point at it. <see cref="Sweep"/> deletes a file
/// that no row names once it has been unnamed for 30 days.
/// </remarks>
public sealed class PhotoFiles(string folder)
{
    /// <summary>How long a file that no row names stays: the time the database copies go back.</summary>
    public static readonly TimeSpan KeepOrphans = TimeSpan.FromDays(30);

    private const string LargeSuffix = ".jpg";
    private const string SmallSuffix = "-small.jpg";
    private const string OrphanSuffix = ".orphan";
    private const string TempSuffix = ".tmp";
    private static readonly TimeSpan KeepTemporary = TimeSpan.FromDays(1);

    public string Folder => folder;

    /// <summary>Returns a new random name: 128 random bits as base64url.</summary>
    public static string NewName() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));

    /// <summary>Writes both versions. When a write fails, no file of this name is left.</summary>
    public async Task WriteAsync(string name, ReadOnlyMemory<byte> large, ReadOnlyMemory<byte> small, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(folder);
        try
        {
            await WriteOneAsync(PathOf(name, small: false), large, cancellationToken);
            await WriteOneAsync(PathOf(name, small: true), small, cancellationToken);
        }
        catch
        {
            Delete(name);
            throw;
        }
    }

    /// <summary>Opens a version for reading, or returns <see langword="null"/> when its file is missing.</summary>
    public FileStream? OpenRead(string name, bool small)
    {
        var path = PathOf(name, small);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true) : null;
    }

    /// <summary>Deletes both versions of a photo at once. Only for a write that did not finish.</summary>
    public void Delete(string name)
    {
        File.Delete(PathOf(name, small: false));
        File.Delete(PathOf(name, small: true));
        File.Delete(PathOf(name, small: false) + TempSuffix);
        File.Delete(PathOf(name, small: true) + TempSuffix);
    }

    /// <summary>
    /// Deletes what is left over: a photo that no name in <paramref name="referenced"/> points at, 30
    /// days after the sweep first saw it unnamed (the first sight leaves an <c>.orphan</c> marker
    /// file, dated <paramref name="now"/>), and a temporary file older than a day. A name that a row
    /// points at again loses its marker. Returns how many photos it deleted.
    /// </summary>
    public int Sweep(IReadOnlySet<string> referenced, DateTimeOffset now)
    {
        if (!Directory.Exists(folder))
            return 0;

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(folder))
        {
            var file = Path.GetFileName(path);
            if (file.EndsWith(TempSuffix, StringComparison.Ordinal))
            {
                if (File.GetLastWriteTimeUtc(path) < now.UtcDateTime - KeepTemporary)
                    File.Delete(path);
            }
            else if (file.EndsWith(SmallSuffix, StringComparison.Ordinal))
            {
                names.Add(file[..^SmallSuffix.Length]);
            }
            else if (file.EndsWith(LargeSuffix, StringComparison.Ordinal))
            {
                names.Add(file[..^LargeSuffix.Length]);
            }
            else if (file.EndsWith(OrphanSuffix, StringComparison.Ordinal))
            {
                names.Add(file[..^OrphanSuffix.Length]);
            }
        }

        var deleted = 0;
        foreach (var name in names)
        {
            var marker = Path.Combine(folder, name + OrphanSuffix);
            var hasFiles = File.Exists(PathOf(name, small: false)) || File.Exists(PathOf(name, small: true));
            if (referenced.Contains(name) || !hasFiles)
            {
                File.Delete(marker);
            }
            else if (!File.Exists(marker))
            {
                File.WriteAllBytes(marker, []);
                File.SetLastWriteTimeUtc(marker, now.UtcDateTime);
            }
            else if (File.GetLastWriteTimeUtc(marker) <= now.UtcDateTime - KeepOrphans)
            {
                File.Delete(PathOf(name, small: false));
                File.Delete(PathOf(name, small: true));
                File.Delete(marker);
                deleted++;
            }
        }

        return deleted;
    }

    private string PathOf(string name, bool small) => Path.Combine(folder, name + (small ? SmallSuffix : LargeSuffix));

    private static async Task WriteOneAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        var temporary = path + TempSuffix;
        await File.WriteAllBytesAsync(temporary, bytes, cancellationToken);
        File.Move(temporary, path, overwrite: false);
    }
}
