namespace RSipe.Lib.Http;

/// <summary>Reads an answer from outside with a limit on its size, for the providers and the link import.</summary>
public static class LimitedRead
{
    /// <summary>
    /// Reads at most <paramref name="maxBytes"/> of the content; a longer answer is refused, not cut: null.
    /// The declared length is checked first, so an answer known to be too big costs no read.
    /// </summary>
    public static async Task<byte[]?> ReadAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > maxBytes)
        {
            return null;
        }

        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }
}
