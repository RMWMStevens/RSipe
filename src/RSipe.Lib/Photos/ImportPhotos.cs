using System.Buffers.Binary;

namespace RSipe.Lib.Photos;

/// <summary>
/// The body of a photo import: one to <see cref="MaxCount"/> JPEGs of the same recipe, in page order. Each photo is its
/// length as four bytes (big-endian), then its bytes. The same format as <c>packPhotos</c> in <c>photo.js</c>.
/// </summary>
public static class ImportPhotos
{
    /// <summary>The most photos in one import.</summary>
    public const int MaxCount = 3;

    /// <summary>The content type of the body.</summary>
    public const string BundleType = "application/vnd.rsipe.import-photos";

    /// <summary>The most bytes of a body: the app's request limit of 1 MiB, which Apache checks too, on the size a request announces.</summary>
    public const int MaxBodyBytes = 1024 * 1024;

    private const int HeaderLength = 4;

    /// <summary>Joins the photos into a body.</summary>
    public static byte[] Pack(IReadOnlyList<ReadOnlyMemory<byte>> photos)
    {
        var body = new byte[photos.Sum(photo => HeaderLength + photo.Length)];
        var position = 0;
        foreach (var photo in photos)
        {
            BinaryPrimitives.WriteUInt32BigEndian(body.AsSpan(position), (uint)photo.Length);
            photo.Span.CopyTo(body.AsSpan(position + HeaderLength));
            position += HeaderLength + photo.Length;
        }

        return body;
    }

    /// <summary>
    /// Splits a body and checks each photo with <see cref="JpegCheck"/>. Returns the first rule broken, or
    /// <see langword="null"/> and the photos.
    /// </summary>
    public static PhotoRule? TryRead(ReadOnlyMemory<byte> body, out IReadOnlyList<ReadOnlyMemory<byte>> photos)
    {
        var found = new List<ReadOnlyMemory<byte>>();
        photos = found;
        var position = 0;
        while (position < body.Length)
        {
            if (found.Count == MaxCount || body.Length - position <= HeaderLength)
                return PhotoRule.Body;

            var length = BinaryPrimitives.ReadUInt32BigEndian(body.Span[position..]);
            position += HeaderLength;
            if (length == 0 || length > body.Length - position)
                return PhotoRule.Body;

            var photo = body.Slice(position, (int)length);
            if (JpegCheck.Check(photo.Span, PhotoLimits.LargeEdge, PhotoLimits.LargeBytes).Broken is { } broken)
                return broken;

            found.Add(photo);
            position += (int)length;
        }

        return found.Count == 0 ? PhotoRule.Body : null;
    }
}
