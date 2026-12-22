using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>
/// Where the keyboard focus goes on pages 2 and 3 of the editor (docs/features/recipe-editor.md). The client has no component
/// tests, so the rules are tested on their own and the markup is read as text. How it behaves in a browser is checked on a
/// running app.
/// </summary>
public sealed partial class EditorFocusTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(1, 2, 1)]
    [InlineData(2, 2, 1)]
    [InlineData(0, 0, -1)]
    public void After_ARemovedRow_GivesTheRowInItsPlaceElseTheOneBefore(int removed, int count, int expected) =>
        Assert.Equal(expected, ListFocus.After(removed, count));

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, false)]
    [InlineData(false, true, false, true)]
    public void UpArrow_AfterAMove_IsThePressedArrowElseTheOther(bool pressedUp, bool canMoveUp, bool canMoveDown, bool expected) =>
        Assert.Equal(expected, ListFocus.UpArrow(pressedUp, canMoveUp, canMoveDown));

    // A selector that names no id focuses nothing, without an error. IngredientForm.razor holds the ids of the line form.
    [Theory]
    [InlineData("Pages/Editor/EditIngredients.razor")]
    [InlineData("Pages/Editor/EditSteps.razor")]
    [InlineData("Components/VariationsEditor.razor")]
    [InlineData("Components/VariationSteps.razor")]
    public void EveryFocusTarget_IsAnIdInTheMarkup(string file)
    {
        var page = File.ReadAllText(Path.Combine(Client, file));
        var markup = page + File.ReadAllText(Path.Combine(Client, "Components", "IngredientForm.razor"));

        var targets = Selector().Matches(page).Select(match => match.Groups[1].Value).Distinct().ToList();

        Assert.NotEmpty(targets);
        foreach (var target in targets)
        {
            // "#line-{index}" is id="line-@number": the fixed start of the name. "#variation-{_kind}-" stands for the three kinds.
            var names = target.StartsWith("variation-{", StringComparison.Ordinal) ? ["variation-Replace-@", "variation-LeaveOut-@", "variation-Add-@"]
                : new[] { target.Contains('{', StringComparison.Ordinal) ? $"{target[..target.IndexOf('{', StringComparison.Ordinal)]}@" : $"{target}\"" };
            Assert.All(names, name => Assert.Contains($"id=\"{name}", markup, StringComparison.Ordinal));
        }
    }

    // In a string of C#: "#name", "#name-{value}" and the two of "#first-{value}, #second".
    [GeneratedRegex("""(?<=[" ])#([A-Za-z][\w-]*(\{[^}]*\})?)""")]
    private static partial Regex Selector();
}
