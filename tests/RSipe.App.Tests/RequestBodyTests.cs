using Microsoft.AspNetCore.Http;
using RSipe.App.Hosting;

namespace RSipe.App.Tests;

public sealed class RequestBodyTests
{
    private const int Limit = 1000;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0, true)]
    [InlineData(Limit, true)]
    [InlineData(Limit + 1, false)]
    [InlineData(Limit * 5, false)]
    public async Task ReadWithin_BodyWithoutContentLength_IsNullOnlyWhenOverTheLimit(int size, bool fits)
    {
        var request = RequestOf(new byte[size], contentLength: null);

        var body = await RequestBody.ReadWithinAsync(request, Limit, Token);

        Assert.Equal(fits, body is not null);
        Assert.Equal(fits ? size : 0, body?.Length ?? 0);
    }

    [Fact]
    public async Task ReadWithin_ContentLengthOverTheLimit_IsNullWithoutReading()
    {
        var stream = new MemoryStream(new byte[Limit + 1]);
        var request = RequestOf(stream, contentLength: Limit + 1);

        var body = await RequestBody.ReadWithinAsync(request, Limit, Token);

        Assert.Null(body);
        Assert.Equal(0, stream.Position);
    }

    private static HttpRequest RequestOf(byte[] bytes, long? contentLength) => RequestOf(new MemoryStream(bytes), contentLength);

    private static HttpRequest RequestOf(Stream body, long? contentLength)
    {
        var context = new DefaultHttpContext();
        context.Request.Body = body;
        context.Request.ContentLength = contentLength;
        return context.Request;
    }
}
