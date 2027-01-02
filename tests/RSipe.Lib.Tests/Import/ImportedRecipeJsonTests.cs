using System.Text.Json;
using RSipe.Lib.Import;

namespace RSipe.Lib.Tests.Import;

public sealed class ImportedRecipeJsonTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Read_WaitingImportWithoutSuggestedText_OpensWithNoSuggestion()
    {
        const string Json = """
            {"name":"Soup","description":null,"yieldAmount":4,"readyInMinutes":null,"sourceName":null,"sourceLink":null,
             "ingredients":[{"text":"2 eggs","section":null}],"steps":["Cook."],"language":"en"}
            """;

        var recipe = JsonSerializer.Deserialize(Json, RSipeJsonContext.Default.ImportedRecipe);

        Assert.NotNull(recipe);
        Assert.Null(Assert.Single(recipe.Ingredients).SuggestedText);
        Assert.Equal("2 eggs", recipe.Ingredients[0].Text);
    }

    [Fact]
    public void Read_NewImportWithAnUnknownField_AnOlderAppStillOpensTheOriginalLine()
    {
        const string Json = """{"text":"2 eggs","section":null,"suggestedText":"2 egg"}""";

        var current = JsonSerializer.Deserialize<ImportedLine>(Json, Web);
        var older = JsonSerializer.Deserialize<LegacyLine>(Json, Web);

        Assert.Equal("2 egg", current!.SuggestedText);
        Assert.Equal("2 eggs", older!.Text);
        Assert.Null(older.Section);
    }

    [Fact]
    public void Write_WithoutASuggestion_OmitsTheOptionalField()
    {
        var json = JsonSerializer.Serialize(new ImportedLine("2 eggs", null), RSipeJsonContext.Default.ImportedLine);

        Assert.DoesNotContain("suggestedText", json, StringComparison.Ordinal);
    }

    private sealed record LegacyLine(string Text, string? Section);
}
