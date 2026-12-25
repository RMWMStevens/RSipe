using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The recipe list call reads the words the typo rule corrected from the answer's X-RSipe-Corrected header.</summary>
public sealed class RecipeApiCorrectionsTests
{
    private static RecipeApi Api(HttpMessageHandler handler, ILogger<RecipeApi>? logger = null)
    {
        var http = FakeFetch.Client(handler);
        return new RecipeApi(http, logger ?? NullLogger<RecipeApi>.Instance, new RecipeMemory(), RecipeKit.Eating(http), RecipeKit.Status(), RecipeKit.Kept());
    }

    [Fact]
    public async Task ListAsync_AnAnswerWithTheCorrectedHeader_GivesTheCorrections()
    {
        var handler = new CorrectedHandler("[{\"typed\":\"seop\",\"words\":[\"soep\"]}]");

        var result = await Api(handler).ListAsync(RecipeQuery.Empty);

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        var correction = Assert.Single(result.Value!.Corrections);
        Assert.Equal("seop", correction.Typed);
        Assert.Equal(["soep"], correction.Words);
    }

    [Fact]
    public async Task ListAsync_AnAnswerWithoutTheHeader_GivesNoCorrections()
    {
        var handler = new CorrectedHandler(null);

        var result = await Api(handler).ListAsync(RecipeQuery.Empty);

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        Assert.Empty(result.Value!.Corrections);
    }

    [Fact]
    public async Task ListAsync_AnUnreadableHeader_LogsAWarningWithoutItsValueAndGivesNoCorrections()
    {
        var logs = new LogCapture();
        var handler = new CorrectedHandler("{not json");

        var result = await Api(handler, NewLogger(logs)).ListAsync(RecipeQuery.Empty);

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        Assert.Empty(result.Value!.Corrections);
        var warning = Assert.Single(logs.Lines);
        Assert.StartsWith("Warning", warning, StringComparison.Ordinal);
        Assert.DoesNotContain("not json", warning, StringComparison.Ordinal);
    }

    private static ILogger<RecipeApi> NewLogger(LogCapture logs) =>
        LoggerFactory.Create(builder => builder.AddProvider(logs)).CreateLogger<RecipeApi>();

    // A server that answers every call with an empty list, with the header when given.
    private sealed class CorrectedHandler(string? corrected) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]", System.Text.Encoding.UTF8, "application/json") };
            if (corrected is not null)
            {
                response.Headers.TryAddWithoutValidation("X-RSipe-Corrected", Uri.EscapeDataString(corrected));
            }

            return Task.FromResult(response);
        }
    }
}
