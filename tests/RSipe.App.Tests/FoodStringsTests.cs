using System.Xml.Linq;
using RSipe.App.Tests.Support;
using RSipe.Lib.Ingredients;

namespace RSipe.App.Tests;

/// <summary>
/// The food rules page and the warnings name every allergen by the key <c>Allergen{name}</c>. An allergen
/// without a text in either language would show an empty box.
/// </summary>
public sealed class FoodStringsTests
{
    [Theory]
    [InlineData("FoodStrings.resx")]
    [InlineData("FoodStrings.nl.resx")]
    public void Allergen_EveryFlag_HasAName_InBothLanguages(string file)
    {
        var path = Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources", file);
        var texts = XDocument.Load(path).Root!.Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string)data.Element("value")!, StringComparer.Ordinal);

        foreach (var allergen in Enum.GetValues<Allergens>().Where(allergen => allergen != Allergens.None))
            Assert.False(string.IsNullOrWhiteSpace(texts.GetValueOrDefault($"Allergen{allergen}")), $"{file} has no text for {allergen}");
    }
}
