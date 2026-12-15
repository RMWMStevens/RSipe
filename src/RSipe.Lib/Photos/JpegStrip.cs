namespace RSipe.Lib.Photos;

/// <summary>
/// Copies a JPEG with only the segments <see cref="JpegCheck"/> accepts, for a photo that did not come from the app's own browser
/// code (a box photo from Open Food Facts): it drops Exif, XMP, colour profiles, comments, an APP0 that is not JFIF and any marker
/// it does not know. It decodes no pixels and needs no image library; the scan data is copied as it is. The browser side of an
/// upload does the same in <c>js/photo.js</c> (<c>stripMetadata</c>).
/// </summary>
public static class JpegStrip
{
    private const byte Prefix = 0xFF;
    private const byte EndOfImage = 0xD9;
    private const byte StartOfScan = 0xDA;
    private const byte FirstApp = 0xE0;

    /// <summary>Returns the cleaned copy, or <see langword="null"/> when <paramref name="bytes"/> are not a well-formed JPEG.</summary>
    public static byte[]? TryStrip(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4 || bytes[0] != Prefix || bytes[1] != 0xD8)
            return null;

        var result = new List<byte>(bytes.Length) { Prefix, 0xD8 };
        var position = 2;
        while (position < bytes.Length)
        {
            if (bytes[position] != Prefix)
                return null;

            while (position < bytes.Length && bytes[position] == Prefix)
            {
                position++;
            }

            if (position >= bytes.Length)
                return null;

            var marker = bytes[position++];
            if (marker == EndOfImage)
            {
                result.AddRange([Prefix, EndOfImage]);
                return [.. result];
            }

            // Only a marker with a length may stand here: not a stuffed zero, TEM, a restart marker or a second start of image.
            if (marker is 0x00 or 0x01 or (>= 0xD0 and <= 0xD8) || position + 2 > bytes.Length)
                return null;

            var length = (bytes[position] << 8) | bytes[position + 1];
            if (length < 2 || position + length > bytes.Length)
                return null;

            var next = marker == StartOfScan ? JpegCheck.SkipScanData(bytes, position + length) : position + length;
            if (IsKept(marker, bytes.Slice(position + 2, length - 2)))
            {
                result.Add(Prefix);
                result.Add(marker);
                result.AddRange(bytes[position..next]);
            }

            position = next;
        }

        return null;
    }

    // The same segments JpegCheck allows, plus the frame headers it reads: a baseline, extended sequential or progressive Huffman frame.
    private static bool IsKept(byte marker, ReadOnlySpan<byte> payload) => marker switch
    {
        0xDB or 0xC4 or 0xDD or StartOfScan or 0xC0 or 0xC1 or 0xC2 => true,
        FirstApp => payload.Length >= 5 && payload[..5].SequenceEqual("JFIF\0"u8),
        _ => false,
    };
}
