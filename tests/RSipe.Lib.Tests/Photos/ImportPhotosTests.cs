using RSipe.Lib.Photos;

namespace RSipe.Lib.Tests.Photos;

public sealed class ImportPhotosTests
{
    private static ReadOnlyMemory<byte> Page(int scanBytes = 2000) => JpegKit.Make(1600, 1200, scanBytes: scanBytes);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TryRead_PackedPhotos_ReturnsEachInPageOrder(int count)
    {
        var pages = Enumerable.Range(0, count).Select(index => Page(1000 + index * 500)).ToList();

        var rule = ImportPhotos.TryRead(ImportPhotos.Pack(pages), out var photos);

        Assert.Null(rule);
        Assert.Equal(pages.Select(page => page.ToArray()), photos.Select(photo => photo.ToArray()));
    }

    [Fact]
    public void TryRead_FourPhotos_Breaks_Body()
    {
        Assert.Equal(PhotoRule.Body, ImportPhotos.TryRead(ImportPhotos.Pack([Page(), Page(), Page(), Page()]), out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    public void TryRead_TooShortBody_Breaks_Body(int length)
    {
        Assert.Equal(PhotoRule.Body, ImportPhotos.TryRead(new byte[length], out var photos));
        Assert.Empty(photos);
    }

    [Fact]
    public void TryRead_LengthPastTheBody_OrZero_Breaks_Body()
    {
        var past = ImportPhotos.Pack([Page()]);
        past[2] = 0xFF;
        var zero = ImportPhotos.Pack([Page()]);
        zero[0] = zero[1] = zero[2] = zero[3] = 0;

        Assert.Equal(PhotoRule.Body, ImportPhotos.TryRead(past, out _));
        Assert.Equal(PhotoRule.Body, ImportPhotos.TryRead(zero, out _));
    }

    [Fact]
    public void TryRead_ABodyWithBytesAfterTheLastPhoto_Breaks_Body()
    {
        byte[] body = [.. ImportPhotos.Pack([Page()]), 1, 2];

        Assert.Equal(PhotoRule.Body, ImportPhotos.TryRead(body, out _));
    }

    [Fact]
    public void TryRead_ThePhotoThatBreaksARule_NamesTheRule()
    {
        Assert.Equal(PhotoRule.Dimensions, ImportPhotos.TryRead(ImportPhotos.Pack([Page(), JpegKit.Make(1601, 100)]), out _));
        Assert.Equal(PhotoRule.NotJpeg, ImportPhotos.TryRead(ImportPhotos.Pack(["not a photo"u8.ToArray()]), out _));
    }
}
