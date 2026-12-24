using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>A recipe list call that gets no answer ends as a failure after its own limit, under the HttpClient's 30 seconds.</summary>
public sealed class RecipeApiListTimeoutTests
{
    private static RecipeApi Api(HttpMessageHandler handler, TimeSpan timeout)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        return new RecipeApi(http, NullLogger<RecipeApi>.Instance, new RecipeMemory(), RecipeKit.Eating(http), RecipeKit.Status(), RecipeKit.Kept()) { ListTimeout = timeout };
    }

    [Fact]
    public async Task ListAsync_NoAnswerInTime_IsFailed()
    {
        var handler = new SilentHandler();

        var result = await Api(handler, TimeSpan.FromMilliseconds(100)).ListAsync(RecipeQuery.Empty);

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task ListAsync_AnAnswerInTime_IsOk()
    {
        var handler = new AnsweringHandler();

        var result = await Api(handler, TimeSpan.FromSeconds(30)).ListAsync(RecipeQuery.Empty);

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        Assert.Empty(result.Value!.Recipes);
    }

    [Fact]
    public void ListTimeout_Default_IsTheHealthChecksTenSeconds()
    {
        var http = new HttpClient(new SilentHandler());
        var api = new RecipeApi(http, NullLogger<RecipeApi>.Instance, new RecipeMemory(), RecipeKit.Eating(http), RecipeKit.Status(), RecipeKit.Kept());

        Assert.Equal(ApiStatus.RequestTimeout, api.ListTimeout);
        Assert.Equal(TimeSpan.FromSeconds(10), api.ListTimeout);
    }

    // A server that takes the connection and never answers: the call ends only when its token is cancelled.
    private sealed class SilentHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private sealed class AnsweringHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]", System.Text.Encoding.UTF8, "application/json") });
    }
}
