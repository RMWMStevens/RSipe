using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The rating calls of <see cref="RecipeApi"/>: what the client makes of the server's answers to a removal.</summary>
public sealed class RecipeRatingClientTests
{
    private readonly Answer _answer = new();
    private readonly RecipeApi _api;

    public RecipeRatingClientTests()
    {
        var http = new HttpClient(_answer) { BaseAddress = new Uri("http://localhost") };
        _api = new RecipeApi(http, NullLogger<RecipeApi>.Instance, new RecipeMemory(), RecipeKit.Eating(http), RecipeKit.Status(), RecipeKit.Kept());
    }

    private sealed class Answer : HttpMessageHandler
    {
        public HttpResponseMessage Response { get; set; } = new(HttpStatusCode.NoContent);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Response);
    }

    // The server answers 204 when the removed rating was the last one: Ok with no ratings, not a failure.
    [Fact]
    public async Task DeleteRating_TheLastRatingRemoved_AnswersOkWithNoRatings()
    {
        var result = await _api.DeleteRatingAsync(7);

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task DeleteRating_OtherRatingsLeft_AnswersThem()
    {
        var view = new RecipeRatingsView(3.0, 1, null, null, null, [new MemberRating("Robin", 3, null, null, null)]);
        _answer.Response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(view, RSipeJsonContext.Default.RecipeRatingsView),
        };

        var result = await _api.DeleteRatingAsync(7);

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        Assert.Equal(3.0, result.Value!.WouldMakeAgainAverage);
        Assert.Equal("Robin", Assert.Single(result.Value.Stars).By);
    }
}
