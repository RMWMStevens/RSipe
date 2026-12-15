namespace RSipe.Lib.Tests.Photos;

/// <summary>
/// Makes synthetic JPEG bytes for the photo checks: the markers a real file has, with a few made-up
/// bytes for the picture. No image library and no real photo. Also compiled into the app's tests.
/// </summary>
public static class JpegKit
{
    /// <summary>
    /// A JPEG of <paramref name="width"/> by <paramref name="height"/> pixels with a JFIF segment, a baseline frame
    /// and one scan. <paramref name="extra"/> goes in before the frame (an Exif or comment segment, for example).
    /// <paramref name="scanBytes"/> sets how many bytes the scan holds, so a test can reach a size.
    /// </summary>
    public static byte[] Make(int width = 640, int height = 480, int scanBytes = 64, byte[]? extra = null)
    {
        var bytes = new List<byte> { 0xFF, 0xD8 };
        // JFIF: version 1.01, no density unit, 1 by 1 density, no thumbnail.
        bytes.AddRange([0xFF, 0xE0, 0x00, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00]);
        if (extra is not null)
        {
            bytes.AddRange(extra);
        }

        // A quantization table: 64 ones.
        bytes.AddRange([0xFF, 0xDB, 0x00, 0x43, 0x00]);
        bytes.AddRange(Enumerable.Repeat((byte)1, 64));
        // The frame: 8 bits, height, width, 3 components.
        bytes.AddRange([0xFF, 0xC0, 0x00, 0x11, 0x08, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 0x03, 0x01, 0x11, 0x00, 0x02, 0x11, 0x00, 0x03, 0x11, 0x00]);
        // The scan header, then bytes that are never 0xFF, with a stuffed 0xFF 0x00 and a restart marker among them.
        bytes.AddRange([0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x00, 0x03, 0x00, 0x00, 0x3F, 0x00]);
        bytes.AddRange([0xFF, 0x00, 0xFF, 0xD0]);
        bytes.AddRange(Enumerable.Range(0, Math.Max(0, scanBytes)).Select(index => (byte)(index % 200 + 1)));
        bytes.AddRange([0xFF, 0xD9]);
        return [.. bytes];
    }

    /// <summary>An Exif (APP1) segment with a few made-up bytes, as a camera writes before it adds its location.</summary>
    public static byte[] Exif() => [0xFF, 0xE1, 0x00, 0x08, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00];

    /// <summary>A comment segment.</summary>
    public static byte[] Comment() => [0xFF, 0xFE, 0x00, 0x05, (byte)'h', (byte)'i', (byte)'!'];
}
