using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests.Support;

/// <summary>An <see cref="IRecipeReader"/> that makes no call: it answers <see cref="Result"/>, or throws <see cref="Failure"/>. It records what it was given.</summary>
public sealed class FakeRecipeReader : IRecipeReader
{
    private readonly Lock _lock = new();
    private int _running;

    public static ImportedRecipe Soup { get; } = new(
        "Tomato soup", "A quick soup.", 4, 30, null, null,
        [new ImportedLine("500 g tomatoes", null), new ImportedLine("1 onion", "For the soup")],
        ["Cook the onion.", "Add the tomatoes and simmer."],
        "en");

    public RecipeReadResult Result { get; set; } = new(Soup, 2100, 410);

    public RecipeReadException? Failure { get; set; }

    /// <summary>When set, every read throws this, as a bug in the reader would.</summary>
    public Exception? Throws { get; set; }

    /// <summary>The size of each photo it was given.</summary>
    public LockedList<int> Photos { get; } = [];

    /// <summary>How many photos each photo read was given.</summary>
    public LockedList<int> PhotoCalls { get; } = [];

    /// <summary>Each text it was given.</summary>
    public LockedList<string> Texts { get; } = [];

    /// <summary>The checked catalogue given to each read.</summary>
    public LockedList<IReadOnlyList<IngredientName>> Catalogues { get; } = [];

    /// <summary>When set, every read waits until the test completes it, as a slow AI would.</summary>
    public TaskCompletionSource? Hold { get; set; }

    /// <summary>The most reads that ran at the same time.</summary>
    public int MostAtOnce { get; private set; }

    public async Task<RecipeReadResult> ReadPhotosAsync(
        IReadOnlyList<ReadOnlyMemory<byte>> jpegs, IReadOnlyList<IngredientName> checkedIngredients, CancellationToken cancellationToken)
    {
        Catalogues.Add(checkedIngredients);
        foreach (var jpeg in jpegs)
        {
            Photos.Add(jpeg.Length);
        }

        PhotoCalls.Add(jpegs.Count);
        lock (_lock)
        {
            MostAtOnce = Math.Max(MostAtOnce, ++_running);
        }

        try
        {
            if (Hold is { } hold)
            {
                await hold.Task.WaitAsync(cancellationToken);
            }

            return await Answer();
        }
        finally
        {
            lock (_lock)
            {
                _running--;
            }
        }
    }

    public async Task<RecipeReadResult> ReadTextAsync(string text, IReadOnlyList<IngredientName> checkedIngredients, CancellationToken cancellationToken)
    {
        Catalogues.Add(checkedIngredients);
        Texts.Add(text);
        lock (_lock)
        {
            MostAtOnce = Math.Max(MostAtOnce, ++_running);
        }

        try
        {
            if (Hold is { } hold)
            {
                await hold.Task.WaitAsync(cancellationToken);
            }

            return await Answer();
        }
        finally
        {
            lock (_lock)
            {
                _running--;
            }
        }
    }

    private Task<RecipeReadResult> Answer()
    {
        if (Throws is { } throws)
        {
            return Task.FromException<RecipeReadResult>(throws);
        }

        return Failure is null ? Task.FromResult(Result) : Task.FromException<RecipeReadResult>(Failure);
    }
}
