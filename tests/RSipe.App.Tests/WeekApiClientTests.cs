using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

/// <summary>How the client reads the two 409 answers of adding a meal: the recipe is planned that day already, or the plan is full.</summary>
public sealed class WeekApiClientTests
{
    private static readonly WeekMealRequest Request = new(null, 5, new DateOnly(2026, 12, 17), 1, 2, 2m, []);

    private static WeekApi Api(HttpResponseMessage answer) =>
        new(new HttpClient(new FixedHandler(answer)) { BaseAddress = new Uri("http://localhost") }, NullLogger<WeekApi>.Instance, Support.RecipeKit.Status());

    [Fact]
    public async Task CreateAsync_A409WithAMealAsJson_IsConflictWithTheMeal()
    {
        var meal = new WeekMeal(9, null, 5, new DateOnly(2026, 12, 17), 1, 2, 2m, []);
        var answer = new HttpResponseMessage(HttpStatusCode.Conflict) { Content = JsonContent.Create(meal, RSipeJsonContext.Default.WeekMeal) };

        var result = await Api(answer).CreateAsync(Request);

        Assert.Equal(ApiOutcome.Conflict, result.Outcome);
        // Not Assert.Equal on the records: they hold an array, which a record compares by reference.
        Assert.NotNull(result.Value);
        Assert.Equal(meal.Id, result.Value.Id);
        Assert.Equal(meal.Day, result.Value.Day);
    }

    [Fact]
    public async Task CreateAsync_A409WithAProblemBody_IsConflictWithoutAValue()
    {
        var answer = new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"title":"The plan is full."}""", System.Text.Encoding.UTF8, "application/problem+json"),
        };

        var result = await Api(answer).CreateAsync(Request);

        Assert.Equal(ApiOutcome.Conflict, result.Outcome);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task CreateAsync_A409WithABrokenMealBody_IsFailed()
    {
        var answer = new HttpResponseMessage(HttpStatusCode.Conflict) { Content = new StringContent("{", System.Text.Encoding.UTF8, "application/json") };

        var result = await Api(answer).CreateAsync(Request);

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
    }

    private sealed class FixedHandler(HttpResponseMessage answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer);
    }
}
