namespace RSipe.App.Hosting;

/// <summary>Reads a request body up to a byte limit.</summary>
public static class RequestBody
{
    /// <summary>
    /// Returns the body of <paramref name="request"/>, or <see langword="null"/> when it holds more than
    /// <paramref name="maxBytes"/>. A body with no <c>Content-Length</c> is read up to one byte past the limit.
    /// </summary>
    public static async Task<ReadOnlyMemory<byte>?> ReadWithinAsync(HttpRequest request, int maxBytes, CancellationToken cancellationToken)
    {
        if (request.ContentLength > maxBytes)
            return null;

        var body = await ReadAtMostAsync(request.Body, maxBytes + 1, cancellationToken);
        // Not `? null : body`: null would convert to an empty ReadOnlyMemory through byte[], and the caller would see an empty body, not too big.
        if (body.Length > maxBytes)
            return null;

        return body;
    }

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
