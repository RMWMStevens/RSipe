using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>A call that changes a recipe drops the recipe from the session memory, also when the call fails (docs/features/loading.md).</summary>
public sealed class RecipeApiMemoryTests
{
    private readonly RecipeMemory _memory = new();
    private readonly Answer _answer = new();
    private readonly RecipeApi _api;

    public RecipeApiMemoryTests()
    {
        _api = new RecipeApi(new HttpClient(_answer) { BaseAddress = new Uri("http://localhost") }, NullLogger<RecipeApi>.Instance, _memory);
    }

    private void Keep(int id) => _memory.Put(RecipeCopyStoreTests.Details(id), _memory.Generation);

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task DeleteAsync_DropsTheRecipe_WhateverTheAnswer(HttpStatusCode status)
    {
        Keep(1);
        Keep(2);
        _answer.Status = status;

        await _api.DeleteAsync(1);

        Assert.Null(_memory.Get(1));
        Assert.NotNull(_memory.Get(2));
    }

    [Fact]
    public async Task PinAsync_DropsTheRecipe()
    {
        Keep(1);

        await _api.PinAsync(1);

        Assert.Null(_memory.Get(1));
    }

    [Fact]
    public async Task UnpinAsync_DropsTheRecipe()
    {
        Keep(1);

        await _api.UnpinAsync(1);

        Assert.Null(_memory.Get(1));
    }

    [Fact]
    public async Task AddAsync_DropsTheRecipe()
    {
        Keep(1);

        await _api.AddAsync(1);

        Assert.Null(_memory.Get(1));
    }

    [Fact]
    public async Task RemoveAddedAsync_DropsTheRecipe()
    {
        Keep(1);

        await _api.RemoveAddedAsync(1);

        Assert.Null(_memory.Get(1));
    }

    [Fact]
    public async Task PublishAsync_DropsTheRecipe()
    {
        Keep(1);

        await _api.PublishAsync(1);

        Assert.Null(_memory.Get(1));
    }

    [Fact]
    public async Task GetAsync_DoesNotDropTheRecipe()
    {
        Keep(1);
        _answer.Status = HttpStatusCode.NotFound;

        await _api.GetAsync(1);

        Assert.NotNull(_memory.Get(1));
    }

    private sealed class Answer : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(Status));
    }
}
