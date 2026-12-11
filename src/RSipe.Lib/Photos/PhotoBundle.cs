using System.Buffers.Binary;

namespace RSipe.Lib.Photos;

/// <summary>
/// The body of a photo upload: the length of the large JPEG as four bytes (big-endian), the large
/// JPEG, then the small JPEG. One call carries both versions, so the two never get out of step.
/// </summary>
public static class PhotoBundle
{
    private const int HeaderLength = 4;

    /// <summary>Joins the two versions into a body.</summary>
    public static byte[] Pack(ReadOnlySpan<byte> large, ReadOnlySpan<byte> small)
    {
        var body = new byte[HeaderLength + large.Length + small.Length];
        BinaryPrimitives.WriteUInt32BigEndian(body, (uint)large.Length);
        large.CopyTo(body.AsSpan(HeaderLength));
        small.CopyTo(body.AsSpan(HeaderLength + large.Length));
        return body;
    }

    /// <summary>
    /// Splits a body and checks both versions with <see cref="JpegCheck"/>. Returns the first rule
    /// broken, or <see langword="null"/> and the photo.
    /// </summary>
    public static PhotoRule? TryRead(ReadOnlyMemory<byte> body, out PhotoUpload? photo)
    {
        photo = null;
        if (body.Length <= HeaderLength)
            return PhotoRule.Body;

        var largeLength = BinaryPrimitives.ReadUInt32BigEndian(body.Span);
        if (largeLength == 0 || largeLength >= body.Length - HeaderLength)
            return PhotoRule.Body;

        var large = body.Slice(HeaderLength, (int)largeLength);
        var small = body[(HeaderLength + (int)largeLength)..];
        var (largeBroken, width, height) = JpegCheck.Check(large.Span, PhotoLimits.LargeEdge, PhotoLimits.LargeBytes);
        if (largeBroken is not null)
            return largeBroken;

        var (smallBroken, smallWidth, smallHeight) = JpegCheck.Check(small.Span, PhotoLimits.SmallEdge, PhotoLimits.SmallBytes);
        if (smallBroken is not null)
            return smallBroken;

        photo = new PhotoUpload(large, width, height, small, smallWidth, smallHeight);
        return null;
    }
}

/// <summary>A checked upload: both versions and their sizes.</summary>
public sealed record PhotoUpload(ReadOnlyMemory<byte> Large, int Width, int Height, ReadOnlyMemory<byte> Small, int SmallWidth, int SmallHeight);
