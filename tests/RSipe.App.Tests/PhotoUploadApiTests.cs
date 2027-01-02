using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Photos;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.Lib.Photos;
using RSipe.Lib.Tests.Photos;

namespace RSipe.App.Tests;

// The photo calls: who may call, what an upload must be, how often, and what it leaves on disk for the sweep. The
// add, replace, remove and read calls are in PhotoApiTests.
public sealed class PhotoUploadApiTests : PhotoApiBase
{
    [Fact]
    public async Task Sweep_DeletesAReplacedPhoto30DaysLater_AndKeepsThePhotoARowNames()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        var replaced = await _author.AddPhotoAsync(recipe.Id);
        var current = await _author.AddPhotoAsync(recipe.Id);
        var sweep = _app.Services.GetRequiredService<PhotoSweepService>();

        await sweep.SweepOnceAsync(Token);
        Assert.Equal(4, Files().Count(name => name.EndsWith(".jpg", StringComparison.Ordinal)));

        _app.Clock.Advance(TimeSpan.FromDays(29));
        await sweep.SweepOnceAsync(Token);
        Assert.Equal(4, Files().Count(name => name.EndsWith(".jpg", StringComparison.Ordinal)));

        _app.Clock.Advance(TimeSpan.FromDays(2));
        await sweep.SweepOnceAsync(Token);
        Assert.DoesNotContain($"{replaced.Name}.jpg", Files());
        Assert.DoesNotContain($"{replaced.Name}-small.jpg", Files());
        Assert.Contains($"{current.Name}.jpg", Files());
        Assert.Contains($"{current.Name}-small.jpg", Files());
    }

    [Fact]
    public async Task Sweep_WhenNoRowExistsButFilesDo_KeepsTheFiles()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
            await database.RecipePhotos.ExecuteDeleteAsync(Token);
        }

        var sweep = _app.Services.GetRequiredService<PhotoSweepService>();
        await sweep.SweepOnceAsync(Token);
        _app.Clock.Advance(TimeSpan.FromDays(31));
        await sweep.SweepOnceAsync(Token);

        Assert.Equal([$"{photo.Name}-small.jpg", $"{photo.Name}.jpg"], Files());
    }

    [Fact]
    public async Task Put_BoxPhotoOnARecipeThatIsNotAProduct_Gets400_AndStoresNothing()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        var response = await _author.PutPhotoAsync(recipe.Id, PhotoKind.Box);

        await AssertRuleAsync(response, PhotoRule.NeedsProduct);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task Calls_ByAnotherMember_FollowTheRecipeRights()
    {
        var draft = await ShareKit.CreateDraftAsync(_author);
        var published = await ShareKit.CreatePublishedAsync(_author);
        var draftPhoto = await _author.AddPhotoAsync(draft.Id);
        var publishedPhoto = await _author.AddPhotoAsync(published.Id);

        // Someone else's draft: not found, for every call.
        Assert.Equal(HttpStatusCode.NotFound, (await _other.GetPhotoAsync(draft.Id, draftPhoto.Name)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _other.PutPhotoAsync(draft.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _other.RemovePhotoAsync(draft.Id, PhotoKind.Dish)).StatusCode);

        // Someone else's published recipe: every member reads, only the author and the admin change.
        Assert.Equal(HttpStatusCode.OK, (await _other.GetPhotoAsync(published.Id, publishedPhoto.Name)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _other.PutPhotoAsync(published.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _other.RemovePhotoAsync(published.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(publishedPhoto, (await _other.GetRecipeAsync(published.Id)).DishPhoto);

        // The author's own photos stayed.
        Assert.Equal(draftPhoto, (await _author.GetRecipeAsync(draft.Id)).DishPhoto);
        Assert.Equal(2, await _app.WithDatabaseAsync(database => database.RecipePhotos.CountAsync(Token)));
    }

    [Fact]
    public async Task Calls_WithoutASignedInMember_Get401()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        var visitor = _app.Visitor();

        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetPhotoAsync(recipe.Id, photo.Name)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PutPhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.RemovePhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);
    }

    [Fact]
    public async Task Put_NoSuchRecipe_Or_NoSuchKind_Gets404()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        Assert.Equal(HttpStatusCode.NotFound, (await _author.PutPhotoAsync(recipe.Id + 100, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _author.PutPhotoAsync($"/api/v1/recipes/{recipe.Id}/photos/plate")).StatusCode);
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("image/jpeg")]
    [InlineData("multipart/form-data")]
    [InlineData("application/x-www-form-urlencoded")]
    [InlineData("text/plain")]
    public async Task Put_WithAnotherContentType_Gets415_AndStoresNothing(string contentType)
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        var response = await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, contentType: contentType);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task Put_BodyThatBreaksARule_Gets400WithTheRuleName_AndStoresNothing()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        await AssertRuleAsync(await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, new byte[] { 1, 2, 3 }), PhotoRule.Body);
        await AssertRuleAsync(await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(new byte[200], PhotoKit.Small())), PhotoRule.NotJpeg);
        await AssertRuleAsync(
            await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(JpegKit.Make(1600, 1200, extra: JpegKit.Exif()), PhotoKit.Small())),
            PhotoRule.Metadata);
        await AssertRuleAsync(
            await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(PhotoKit.Large(1601, 100), PhotoKit.Small())),
            PhotoRule.Dimensions);
        await AssertRuleAsync(
            await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(PhotoKit.Large(), PhotoKit.Small(321, 100))),
            PhotoRule.Dimensions);
        await AssertRuleAsync(
            await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(JpegKit.Make(1600, 1200, scanBytes: PhotoLimits.LargeBytes), PhotoKit.Small())),
            PhotoRule.Bytes);
        Assert.Empty(Files());
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.RecipePhotos.CountAsync(Token)));
    }

    [Fact]
    public async Task Put_BodyLargerThanAnyUploadCanBe_Gets400_WithoutBeingReadWhole()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        var response = await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, new byte[PhotoLimits.LargeBytes + PhotoLimits.SmallBytes + 100]);

        await AssertRuleAsync(response, PhotoRule.Bytes);
    }

    [Fact]
    public async Task Put_AboveTheHourlyLimit_Gets429WithRetryAfter_ThenWorksAfterAnHour()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        for (var i = 0; i < PhotoOrchestrator.UploadsPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);
        }

        var refused = await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.InRange(int.Parse(refused.Headers.GetValues("Retry-After").Single(), System.Globalization.CultureInfo.InvariantCulture), 1, 3600);
        // Another member has a count of their own, and a read is not an upload.
        var otherRecipe = await ShareKit.CreateDraftAsync(_other);
        Assert.Equal(HttpStatusCode.OK, (await _other.PutPhotoAsync(otherRecipe.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _author.GetPhotoAsync(recipe.Id, (await _author.GetRecipeAsync(recipe.Id)).DishPhoto!.Name)).StatusCode);

        _app.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.OK, (await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);
    }

    [Fact]
    public async Task Get_NameThatIsNotAName_Gets404()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        await _author.AddPhotoAsync(recipe.Id);

        foreach (var name in new[] { "short", new string('a', 22), "..%2F..%2Frsipe.db", new string('a', 21) + "." })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await _author.GetPhotoAsync(recipe.Id, name)).StatusCode);
        }
    }

    [Fact]
    public async Task Get_APhotoOfAnotherRecipe_Gets404()
    {
        var first = await ShareKit.CreatePublishedAsync(_author);
        var second = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(first.Id);

        Assert.Equal(HttpStatusCode.NotFound, (await _author.GetPhotoAsync(second.Id, photo.Name)).StatusCode);
    }

    [Fact]
    public async Task Put_LogsTheRecipeAndTheRule_NeverTheNameOrTheBytes()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(new byte[200], PhotoKit.Small()));
        await _author.GetPhotoAsync(recipe.Id, photo.Name);
        await _author.GetPhotoAsync(recipe.Id, new string('z', 22));

        var lines = _app.Logs.Lines;
        Assert.Contains(lines, line => line.Contains($"Recipe {recipe.Id}: photo save done", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("breaks the rule NotJpeg", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains(photo.Name, StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains(new string('z', 22), StringComparison.Ordinal));
    }
}
