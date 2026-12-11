namespace RSipe.App.Hosting;

/// <summary>Reads a request body up to a byte limit.</summary>
public static class RequestBody
{
    /// <summary>
    /// Returns at most <paramref name="maxBytes"/> bytes of <paramref name="stream"/>. A caller that must
    /// know whether the body is too big asks for its limit plus one and checks the length.
    /// </summary>
    public static async Task<ReadOnlyMemory<byte>> ReadAtMostAsync(Stream stream, int maxBytes, CancellationToken cancellationToken)
    {
        var buffer = new byte[maxBytes];
        var length = 0;
        int read;
        while (length < maxBytes && (read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken)) > 0)
        {
            length += read;
        }

        return buffer.AsMemory(0, length);
    }
}
