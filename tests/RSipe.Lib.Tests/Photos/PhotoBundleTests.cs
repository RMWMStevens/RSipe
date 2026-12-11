using RSipe.Lib.Photos;

namespace RSipe.Lib.Tests.Photos;

public sealed class PhotoBundleTests
{
    private static byte[] Large => JpegKit.Make(1600, 1200, scanBytes: 2000);

    private static byte[] Small => JpegKit.Make(320, 240, scanBytes: 500);

    [Fact]
    public void TryRead_PackedPair_ReturnsBothVersionsAndTheirSizes()
    {
        var rule = PhotoBundle.TryRead(PhotoBundle.Pack(Large, Small), out var photo);

        Assert.Null(rule);
        Assert.NotNull(photo);
        Assert.Equal(Large, photo.Large.ToArray());
        Assert.Equal(Small, photo.Small.ToArray());
        Assert.Equal((1600, 1200, 320, 240), (photo.Width, photo.Height, photo.SmallWidth, photo.SmallHeight));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    public void TryRead_TooShortBody_Breaks_Body(int length)
    {
        Assert.Equal(PhotoRule.Body, PhotoBundle.TryRead(new byte[length], out var photo));
        Assert.Null(photo);
    }

    [Fact]
    public void TryRead_LengthPastTheBody_Breaks_Body()
    {
        var body = PhotoBundle.Pack(Large, Small);
        body[3] = 0xFF;
        body[2] = 0xFF;

        Assert.Equal(PhotoRule.Body, PhotoBundle.TryRead(body, out _));
    }

    [Fact]
    public void TryRead_ZeroLength_Breaks_Body()
    {
        var body = PhotoBundle.Pack(Large, Small);
        body[2] = 0;
        body[3] = 0;

        Assert.Equal(PhotoRule.Body, PhotoBundle.TryRead(body, out _));
    }

    [Fact]
    public void TryRead_LargeVersionOverTheEdge_Breaks_Dimensions()
    {
        var body = PhotoBundle.Pack(JpegKit.Make(1601, 100), Small);

        Assert.Equal(PhotoRule.Dimensions, PhotoBundle.TryRead(body, out _));
    }

    [Fact]
    public void TryRead_SmallVersionOverItsEdge_Breaks_Dimensions()
    {
        var body = PhotoBundle.Pack(Large, JpegKit.Make(321, 100));

        Assert.Equal(PhotoRule.Dimensions, PhotoBundle.TryRead(body, out _));
    }

    [Fact]
    public void TryRead_SmallVersionOverItsBytes_Breaks_Bytes()
    {
        var body = PhotoBundle.Pack(Large, JpegKit.Make(320, 240, scanBytes: PhotoLimits.SmallBytes));

        Assert.Equal(PhotoRule.Bytes, PhotoBundle.TryRead(body, out _));
    }

    [Fact]
    public void TryRead_ExifInTheSmallVersion_Breaks_Metadata()
    {
        var body = PhotoBundle.Pack(Large, JpegKit.Make(320, 240, extra: JpegKit.Exif()));

        Assert.Equal(PhotoRule.Metadata, PhotoBundle.TryRead(body, out _));
    }

    [Fact]
    public void TryRead_NotJpegInside_Breaks_NotJpeg()
    {
        var body = PhotoBundle.Pack(new byte[100], Small);

        Assert.Equal(PhotoRule.NotJpeg, PhotoBundle.TryRead(body, out _));
    }
}
