using RSipe.Lib.Photos;

namespace RSipe.Lib.Tests.Photos;

public sealed class JpegCheckTests
{
    private const int Edge = PhotoLimits.LargeEdge;
    private const int Bytes = PhotoLimits.LargeBytes;

    [Fact]
    public void Check_WellFormedJpeg_PassesAndReadsTheFrameSize()
    {
        var (broken, width, height) = JpegCheck.Check(JpegKit.Make(1600, 900), Edge, Bytes);

        Assert.Null(broken);
        Assert.Equal(1600, width);
        Assert.Equal(900, height);
    }

    [Theory]
    [InlineData(1601, 900)]
    [InlineData(900, 1601)]
    public void Check_FrameOverTheLimit_Breaks_Dimensions(int width, int height)
    {
        var (broken, _, _) = JpegCheck.Check(JpegKit.Make(width, height), Edge, Bytes);

        Assert.Equal(PhotoRule.Dimensions, broken);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 0)]
    [InlineData(0, 100)]
    public void Check_FrameWithNoSize_Breaks_NotJpeg(int width, int height)
    {
        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(JpegKit.Make(width, height), Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_SecondFrameAfterAFrameWithNoSize_Breaks_NotJpeg()
    {
        byte[] emptyFrame = [0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x64, 0x00, 0x00, 0x03, 0x01, 0x11, 0x00, 0x02, 0x11, 0x00, 0x03, 0x11, 0x00];

        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(JpegKit.Make(extra: emptyFrame), Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_MoreBytesThanTheLimit_Breaks_Bytes()
    {
        var jpeg = JpegKit.Make(scanBytes: 5000);

        Assert.Equal(PhotoRule.Bytes, JpegCheck.Check(jpeg, Edge, jpeg.Length - 1).Broken);
        Assert.Null(JpegCheck.Check(jpeg, Edge, jpeg.Length).Broken);
    }

    [Fact]
    public void Check_ExifSegment_Breaks_Metadata()
    {
        Assert.Equal(PhotoRule.Metadata, JpegCheck.Check(JpegKit.Make(extra: JpegKit.Exif()), Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_CommentSegment_Breaks_Metadata()
    {
        Assert.Equal(PhotoRule.Metadata, JpegCheck.Check(JpegKit.Make(extra: JpegKit.Comment()), Edge, Bytes).Broken);
    }

    [Theory]
    [InlineData(0xE1)]
    [InlineData(0xE2)]
    [InlineData(0xED)]
    [InlineData(0xEF)]
    public void Check_AppSegmentOtherThanJfif_Breaks_Metadata(byte marker)
    {
        byte[] segment = [0xFF, marker, 0x00, 0x04, 0x01, 0x02];

        Assert.Equal(PhotoRule.Metadata, JpegCheck.Check(JpegKit.Make(extra: segment), Edge, Bytes).Broken);
    }

    [Theory]
    [InlineData(0xF0)]
    [InlineData(0xFD)]
    [InlineData(0xDC)]
    [InlineData(0xCC)]
    public void Check_UnknownSegmentMarker_Breaks_Metadata(byte marker)
    {
        byte[] segment = [0xFF, marker, 0x00, 0x04, 0x01, 0x02];

        Assert.Equal(PhotoRule.Metadata, JpegCheck.Check(JpegKit.Make(extra: segment), Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_AppZeroSegmentThatIsNotJfif_Breaks_Metadata()
    {
        byte[] segment = [0xFF, 0xE0, 0x00, 0x0A, (byte)'A', (byte)'V', (byte)'I', (byte)'1', 0x00, 0x00, 0x00, 0x00];

        Assert.Equal(PhotoRule.Metadata, JpegCheck.Check(JpegKit.Make(extra: segment), Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_SecondJfifSegment_Passes()
    {
        byte[] segment = [0xFF, 0xE0, 0x00, 0x07, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0x00];

        Assert.Null(JpegCheck.Check(JpegKit.Make(extra: segment), Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_NoStartMarker_Breaks_NotJpeg()
    {
        var jpeg = JpegKit.Make();
        jpeg[0] = 0x00;

        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(jpeg, Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_NoEndMarker_Breaks_NotJpeg()
    {
        var jpeg = JpegKit.Make();

        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(jpeg.AsSpan(0, jpeg.Length - 2), Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_BytesAfterTheEndMarker_Breaks_NotJpeg()
    {
        byte[] jpeg = [.. JpegKit.Make(), 0xFF, 0xD9];

        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(jpeg, Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_SegmentLongerThanTheFile_Breaks_NotJpeg()
    {
        var jpeg = JpegKit.Make();
        // The JFIF segment says it holds 4000 bytes.
        jpeg[4] = 0x0F;
        jpeg[5] = 0xA0;

        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(jpeg, Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_NoScan_Breaks_NotJpeg()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x10, 0x00, 0x10, 0x03, 0x01, 0x11, 0x00, 0x02, 0x11, 0x00, 0x03, 0x11, 0x00, 0xFF, 0xD9];

        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(jpeg, Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_LosslessFrame_Breaks_NotJpeg()
    {
        var jpeg = JpegKit.Make();
        var frame = Array.IndexOf(jpeg, (byte)0xC0, 20);
        jpeg[frame] = 0xC3;

        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(jpeg, Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_PngBytes_Break_NotJpeg()
    {
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];

        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(png, Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_EmptyAndTinyInput_Break_NotJpeg()
    {
        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check([], Edge, Bytes).Broken);
        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check([0xFF, 0xD8, 0xFF], Edge, Bytes).Broken);
    }

    [Fact]
    public void Check_MetadataMarkerInsideScanData_IsNotASegment()
    {
        // 0xFF 0xE1 inside scan data cannot occur (0xFF is stuffed), but a stuffed 0xFF 0x00 and a restart marker pass.
        Assert.Null(JpegCheck.Check(JpegKit.Make(scanBytes: 300), Edge, Bytes).Broken);
    }
}
