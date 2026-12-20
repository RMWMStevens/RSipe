using RSipe.Lib.Import;

namespace RSipe.App.Tests.Support;

/// <summary>An <see cref="IRecipeReader"/> that makes no call: it answers <see cref="Result"/>, or throws <see cref="Failure"/>. It records what it was given.</summary>
public sealed class FakeRecipeReader : IRecipeReader
{
    public static ImportedRecipe Soup { get; } = new(
        "Tomato soup", "A quick soup.", 4, 30, null, null,
        [new ImportedLine("500 g tomatoes", null), new ImportedLine("1 onion", "For the soup")],
        ["Cook the onion.", "Add the tomatoes and simmer."],
        "en");

    public RecipeReadResult Result { get; set; } = new(Soup, 2100, 410);

    public RecipeReadException? Failure { get; set; }

    /// <summary>The size of each photo it was given.</summary>
    public List<int> Photos { get; } = [];

    /// <summary>Each text it was given.</summary>
    public List<string> Texts { get; } = [];

    public Task<RecipeReadResult> ReadPhotoAsync(ReadOnlyMemory<byte> jpeg, CancellationToken cancellationToken)
    {
        Photos.Add(jpeg.Length);
        return Answer();
    }

    public Task<RecipeReadResult> ReadTextAsync(string text, CancellationToken cancellationToken)
    {
        Texts.Add(text);
        return Answer();
    }

    private Task<RecipeReadResult> Answer() => Failure is null ? Task.FromResult(Result) : Task.FromException<RecipeReadResult>(Failure);
}
