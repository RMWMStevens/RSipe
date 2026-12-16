using RSipe.Lib.Photos;

namespace RSipe.Lib.Tests.Photos;

public sealed class JpegStripTests
{
    [Fact]
    public void TryStrip_CleanJpeg_IsCopiedAsItIs()
    {
        var jpeg = JpegKit.Make();

        Assert.Equal(jpeg, JpegStrip.TryStrip(jpeg));
    }

    [Theory]
    [InlineData("exif")]
    [InlineData("comment")]
    public void TryStrip_ExifOrComment_IsDroppedAndTheResultPassesTheCheck(string kind)
    {
        var extra = kind == "exif" ? JpegKit.Exif() : JpegKit.Comment();
        var dirty = JpegKit.Make(extra: extra);
        Assert.Equal(PhotoRule.Metadata, JpegCheck.Check(dirty, 1600, 800 * 1024).Broken);

        var clean = JpegStrip.TryStrip(dirty);

        Assert.NotNull(clean);
        Assert.Equal(JpegKit.Make(), clean);
        Assert.Null(JpegCheck.Check(clean, 1600, 800 * 1024).Broken);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1, 2, 3, 4, 5 })]
    public void TryStrip_NotAJpeg_GivesNull(byte[] bytes) =>
        Assert.Null(JpegStrip.TryStrip(bytes));

    // A JPEG with its markers but no frame passes the strip and fails the check that follows it.
    [Fact]
    public void TryStrip_MarkersWithoutAFrame_FailsTheCheck()
    {
        var result = JpegStrip.TryStrip(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 });

        Assert.NotNull(result);
        Assert.Equal(PhotoRule.NotJpeg, JpegCheck.Check(result, 1600, 800 * 1024).Broken);
    }

    [Fact]
    public void TryStrip_CutOffJpeg_GivesNull()
    {
        var jpeg = JpegKit.Make();

        Assert.Null(JpegStrip.TryStrip(jpeg.AsSpan(0, jpeg.Length - 8)));
    }
}
