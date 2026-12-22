using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The offline copies of recipes with the pieces around them in memory: the backend, the recipe API, the health check's verdict,
/// the start screen's list and the recipe memory. Each test class starts from it, so every test gets fresh ones.
/// </summary>
public abstract class RecipeCopiesBase
{
    protected readonly FakeRecipeCopies _backend = new();
    protected readonly Api _api = new();
    protected readonly RecipeListStore _list = new(new FakeStorage());
    protected readonly RecipeMemory _memory = new();
    protected readonly RecipeCopyStore _store;
    protected readonly RecipeCopies _copies;
    protected readonly FakeStatus _status = new();
    protected readonly AccountStore _account;
    protected readonly DeviceRecipeStore _device = RecipeKit.Device();

    protected RecipeCopiesBase()
    {
        _store = new RecipeCopyStore(_backend, NullLogger<RecipeCopyStore>.Instance);
        _account = RecipeKit.Account(_store, _list, _memory);
        _copies = CopiesWith(_list);
    }

    // The offline copies over the same backend, API and memory, with another start screen list.
    protected RecipeCopies CopiesWith(RecipeListStore list)
    {
        var http = new HttpClient(_api) { BaseAddress = new Uri("http://localhost") };
        return new RecipeCopies(new RecipeApi(http, NullLogger<RecipeApi>.Instance, _memory, RecipeKit.Eating(http), RecipeKit.Status(), RecipeKit.Kept()), _store, list, _status, _memory, _account, _device);
    }

    public enum ApiMode { Online, Offline, Unavailable, SignedOut, NotFound }

    protected static RecipeSummary Summary(int id, int version = 1) =>
        new(id, $"Recipe {id}", RecipeTypes.Dinner, null, "Cook", false, true, Version: version);

    protected void ServerHolds(params (int Id, int Version)[] recipes)
    {
        foreach (var (id, version) in recipes)
        {
            _api.Recipes[id] = RecipeKit.Details(id, version);
        }
        _list.Update([.. recipes.Select(recipe => Summary(recipe.Id, recipe.Version))]);
    }

    // The health check's verdict, set by a test.
    protected sealed class FakeStatus() : ApiStatus(null!, null!, null!, NullLogger<ApiStatus>.Instance)
    {
        public bool Unreachable { get; set; }

        public override bool IsUnreachable => Unreachable;
    }

    // The recipe API in memory: GET /api/v1/recipes/{id}.
    protected sealed class Api : HttpMessageHandler
    {
        public Dictionary<int, RecipeDetails> Recipes { get; } = [];

        public List<int> Fetched { get; } = [];

        public ApiMode Mode { get; set; }

        public int Calls { get; private set; }

        public Action? OnFirstCall { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (OnFirstCall is { } first)
            {
                OnFirstCall = null;
                first();
            }

            var id = int.Parse(request.RequestUri!.Segments[^1], System.Globalization.CultureInfo.InvariantCulture);
            switch (Mode)
            {
                case ApiMode.Offline:
                    throw new HttpRequestException("No connection.");
                case ApiMode.Unavailable:
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
                case ApiMode.SignedOut:
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
                case ApiMode.NotFound:
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            if (!Recipes.TryGetValue(id, out var recipe))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

            Fetched.Add(id);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(recipe, RSipeJsonContext.Default.RecipeDetails) });
        }
    }
}
