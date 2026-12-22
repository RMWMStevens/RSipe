using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests.Support;

/// <summary>An outbox over fake storage and a recipe API in memory that records each create and save.</summary>
internal sealed class OutboxKit
{
    public OutboxKit()
    {
        var http = new HttpClient(Server) { BaseAddress = new Uri("http://localhost") };
        var memory = new RecipeMemory();
        var copyStore = new RecipeCopyStore(new FakeRecipeCopies(), NullLogger<RecipeCopyStore>.Instance);
        var list = new RecipeListStore(Storage);
        Account = RecipeKit.Account(Storage);
        Store = RecipeKit.Device(Storage);
        Shopping = new ShoppingStore(Storage);
        Cooking = new CookingStore(Storage);
        Kept = new KeptIngredients(Storage);
        var recipes = new RecipeApi(http, NullLogger<RecipeApi>.Instance, memory, RecipeKit.Eating(http), RecipeKit.Status(), Kept);
        var copies = new RecipeCopies(recipes, copyStore, list, Status, memory, Account, Store);
        Outbox = new Outbox(
            Store,
            recipes,
            new ImportJobApi(http, NullLogger<ImportJobApi>.Instance, RecipeKit.Status()),
            new ImportApi(http, NullLogger<ImportApi>.Instance, RecipeKit.Status(), Kept),
            Kept,
            Status,
            Account,
            Editor,
            list,
            copies,
            Shopping,
            Cooking);
    }

    public FakeStorage Storage { get; } = new();

    public FakeServer Server { get; } = new();

    public FakeStatus Status { get; } = new();

    public RecipeEditor Editor { get; } = new();

    public AccountStore Account { get; }

    public DeviceRecipeStore Store { get; }

    public ShoppingStore Shopping { get; }

    public CookingStore Cooking { get; }

    public KeptIngredients Kept { get; }

    public Outbox Outbox { get; }

    /// <summary>Types a recipe with the name <paramref name="name"/> in the editor and saves it to the device, as the editor does.</summary>
    public int Keep(string name, int? id = null, int version = 0)
    {
        if (id is null || !Editor.Holds(id))
        {
            Editor.StartNew();
        }
        Editor.Draft!.Name = name;
        var (save, _) = Editor.ToSave();
        return Outbox.Keep(id, save, StoredForm.Of(Editor.Draft), version, isPublished: false, importJobId: null);
    }

    public sealed class FakeStatus() : ApiStatus(null!, null!, null!, NullLogger<ApiStatus>.Instance)
    {
        public bool Unreachable { get; set; }

        public override bool IsUnreachable => Unreachable;
    }

    /// <summary>Answers a create with the id 41 and a save with the next version. <see cref="Answers"/> overrides the next calls.</summary>
    public sealed class FakeServer : HttpMessageHandler
    {
        public const int NewId = 41;

        public List<(HttpMethod Method, string Path, RecipeSave Save)> Sent { get; } = [];

        /// <summary>The status of each next call; null is no answer at all.</summary>
        public Queue<HttpStatusCode?> Answers { get; } = new();

        /// <summary>Runs while a create or save is on its way.</summary>
        public Action? DuringCall { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // The calls that follow a landed save (the copy of the recipe) get nothing.
            if (request.Content is null)
                return new HttpResponseMessage(HttpStatusCode.NotFound);

            var save = (await request.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeSave, cancellationToken))!;
            Sent.Add((request.Method, request.RequestUri!.AbsolutePath, save));
            var during = DuringCall;
            DuringCall = null;
            during?.Invoke();

            var status = Answers.Count > 0 ? Answers.Dequeue() : HttpStatusCode.OK;
            if (status is null)
                throw new HttpRequestException("No connection.");
            if (status != HttpStatusCode.OK)
                return new HttpResponseMessage(status.Value);

            var id = request.Method == HttpMethod.Post ? NewId : int.Parse(request.RequestUri.Segments[^1], System.Globalization.CultureInfo.InvariantCulture);
            var answer = RecipeKit.Details(id, save.Version + 1, save.Name) with { IsDraft = true };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(answer, RSipeJsonContext.Default.RecipeDetails) };
        }
    }
}
