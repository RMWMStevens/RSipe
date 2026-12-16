namespace RSipe.Lib.Photos;

/// <summary>
/// Checks that bytes are a well-formed JPEG that holds no metadata, and reads its size. It walks the
/// segments only: it decodes no pixels and needs no image library. The browser makes the photo and
/// sends none of that metadata, so the server rejects it instead of removing it (deny by default).
/// </summary>
public static class JpegCheck
{
    private const byte Prefix = 0xFF;
    private const byte StartOfImage = 0xD8;
    private const byte EndOfImage = 0xD9;
    private const byte StartOfScan = 0xDA;
    private const byte FirstApp = 0xE0;

    /// <summary>
    /// The first rule the bytes break, or <see langword="null"/> when they pass; then the size of the frame.
    /// Passing needs start and end markers, a baseline, extended sequential or progressive Huffman frame of at most
    /// <paramref name="maxEdge"/> pixels on each edge, at most <paramref name="maxBytes"/> bytes, and no
    /// segment but the quantization and Huffman tables, a restart interval, the scan header and an APP0 segment
    /// that is JFIF: no APP1 to APP15, no comment and no unknown marker.
    /// </summary>
    public static (PhotoRule? Broken, int Width, int Height) Check(ReadOnlySpan<byte> bytes, int maxEdge, int maxBytes)
    {
        if (bytes.Length > maxBytes)
            return (PhotoRule.Bytes, 0, 0);
        if (bytes.Length < 4 || bytes[0] != Prefix || bytes[1] != StartOfImage || bytes[^2] != Prefix || bytes[^1] != EndOfImage)
            return (PhotoRule.NotJpeg, 0, 0);

        var position = 2;
        int width = 0, height = 0;
        var scans = 0;
        while (position < bytes.Length)
        {
            if (bytes[position] != Prefix)
                return (PhotoRule.NotJpeg, 0, 0);
            while (position < bytes.Length && bytes[position] == Prefix)
            {
                position++;
            }
            if (position >= bytes.Length)
                return (PhotoRule.NotJpeg, 0, 0);

            var marker = bytes[position++];
            if (marker == EndOfImage)
                return Finish(position == bytes.Length && width > 0 && scans > 0, width, height, maxEdge);

            // Only a marker with a length may stand here: not a stuffed zero, TEM or a restart marker.
            if (marker is 0x00 or 0x01 or StartOfImage or (>= 0xD0 and <= 0xD7))
                return (PhotoRule.NotJpeg, 0, 0);
            if (position + 2 > bytes.Length)
                return (PhotoRule.NotJpeg, 0, 0);

            var length = (bytes[position] << 8) | bytes[position + 1];
            if (length < 2 || position + length > bytes.Length)
                return (PhotoRule.NotJpeg, 0, 0);

            // Baseline, extended sequential and progressive Huffman frames; the other frame types are not what a browser writes.
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                if (marker is not (0xC0 or 0xC1 or 0xC2) || width > 0 || length < 8)
                    return (PhotoRule.NotJpeg, 0, 0);
                height = (bytes[position + 3] << 8) | bytes[position + 4];
                width = (bytes[position + 5] << 8) | bytes[position + 6];
                if (width == 0 || height == 0)
                    return (PhotoRule.NotJpeg, 0, 0);
            }
            else if (!IsAllowedSegment(marker, bytes.Slice(position + 2, length - 2)))
            {
                return (PhotoRule.Metadata, 0, 0);
            }

            position += length;
            if (marker == StartOfScan)
            {
                scans++;
                position = SkipScanData(bytes, position);
            }
        }

        return (PhotoRule.NotJpeg, 0, 0);
    }

    // The segments a browser's JPEG has besides the frame: the quantization and Huffman tables, the restart
    // interval, the scan header and a JFIF header. Any other segment (comment, Exif, a profile, an unknown
    // marker, an APP0 that is not JFIF) can carry data the photo should not have.
    private static bool IsAllowedSegment(byte marker, ReadOnlySpan<byte> payload) => marker switch
    {
        0xDB or 0xC4 or 0xDD or StartOfScan => true,
        FirstApp => payload.Length >= 5 && payload[..5].SequenceEqual("JFIF\0"u8),
        _ => false,
    };

    private static (PhotoRule? Broken, int Width, int Height) Finish(bool wellFormed, int width, int height, int maxEdge)
    {
        if (!wellFormed)
            return (PhotoRule.NotJpeg, 0, 0);
        return width > maxEdge || height > maxEdge ? (PhotoRule.Dimensions, width, height) : (null, width, height);
    }

    // Returns the position of the next marker's prefix. In scan data FF is followed by 00 (a stuffed byte), a restart
    // marker or fill; anything else is the next marker.
    internal static int SkipScanData(ReadOnlySpan<byte> bytes, int position)
    {
        while (position < bytes.Length)
        {
            if (bytes[position] != Prefix)
            {
                position++;
                continue;
            }

            if (position + 1 >= bytes.Length)
                return bytes.Length;
            var next = bytes[position + 1];
            if (next == 0x00 || next is >= 0xD0 and <= 0xD7)
            {
                position += 2;
            }
            else if (next == Prefix)
            {
                position++;
            }
            else
            {
                return position;
            }
        }

        return position;
    }
}
