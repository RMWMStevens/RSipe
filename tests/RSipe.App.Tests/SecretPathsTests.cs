using Microsoft.AspNetCore.Http;
using RSipe.App.Telemetry;
using RSipe.Lib.Accounts;
using RSipe.Lib.Photos;
using RSipe.Lib.Sharing;

namespace RSipe.App.Tests;

public sealed class SecretPathsTests
{
    private const string Name = "AbCdEfGhIjKlMnOpQrStUv";

    [Theory]
    [InlineData("/api/v1/recipes/5/photos/" + Name, PhotoPaths.ImageRoute)]
    [InlineData("/api/v1/recipes/5/photos/" + Name + "/small", PhotoPaths.ImageRoute + "/small")]
    [InlineData("/api/v1/recipes/5/Photos/" + Name, PhotoPaths.ImageRoute)]
    [InlineData("/api/v1/recipes/5/photos/" + Name + "/Small", PhotoPaths.ImageRoute + "/small")]
    [InlineData("/r/abc123/photo/" + Name, PhotoPaths.SharedRoute)]
    [InlineData("/r/abc123/photo/" + Name + "/small", PhotoPaths.SharedRoute + "/small")]
    [InlineData("/r/abc123/PHOTO/" + Name, PhotoPaths.SharedRoute)]
    [InlineData("/r/abc123", SharePaths.PublicRoute)]
    [InlineData("/api/v1/auth/code/abc", AccountPaths.CodeStatusRoute)]
    [InlineData("/api/v1/products/5412345678908", "/api/v1/products/{barcode}")]
    [InlineData("/api/v1/Products/5412345678908/cooking-time", "/api/v1/products/{barcode}/cooking-time")]
    [InlineData("/app/products/5412345678908", "/app/products/{barcode}")]
    [InlineData("/App/Products/5412345678908", "/app/products/{barcode}")]
    public void RouteOf_APathWithASecret_ReturnsTheRoute(string path, string expected) =>
        Assert.Equal(expected, SecretPaths.RouteOf(new PathString(path)));

    [Theory]
    [InlineData("/api/v1/recipes")]
    [InlineData("/api/v1/recipes/5")]
    [InlineData("/api/v1/recipes/5/photos/dish")]
    [InlineData("/api/v1/recipes/5/photos/box")]
    [InlineData("/api/v1/auth/code")]
    [InlineData("/api/v1/products")]
    [InlineData("/app/")]
    public void RouteOf_APathWithNoSecret_ReturnsNull(string path) =>
        Assert.Null(SecretPaths.RouteOf(new PathString(path)));
}
