using System.Text.Json.Nodes;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>"Make my own version": what the editor starts with, and what the device keeps of the copy until it is sent.</summary>
public sealed class RecipeCopyDraftTests
{
    private const string Original = "recipes/5?from=find";

    private static readonly IngredientName Chicken = new(2, "kip", null, "chicken", null);
    private static readonly IngredientName Rice = new(3, "rijst", null, "rice", null);
    private static readonly IngredientName Tofu = new(4, "tofu", null, "tofu", null);

    [Fact]
    public void Copy_OfATranslationOverALimit_IsCutSoItCanBeSaved()
    {
        var source = Source();
        var longSection = new string('s', RecipeRules.SectionMax + 1);
        var translated = source with
        {
            Name = new string('n', RecipeRules.NameMax + 1),
            Ingredients = [Line(Chicken, longSection)],
            Steps = [new(new string('t', RecipeRules.StepTextMax + 1), null, false)],
            Variations = [new(new string('v', RecipeRules.VariationNameMax + 1), [new(VariationChangeKind.Add, null, Line(Tofu, longSection))], [])],
        };

        var save = Copy(source, translated, 0).ToSave().Save;

        Assert.Empty(RecipeRules.CheckSave(save));
        Assert.EndsWith("…", Assert.Single(save.Steps).Text, StringComparison.Ordinal);
        Assert.Contains(RecipeRules.CheckPublish(save), error => error.Rule == RecipeRule.HasGap);
    }

    private static RecipeIngredientLine Line(IngredientName name, string? section = null) => new(100m, Unit.Gram, name, section, "diced", false);

    // Another member's published recipe with two variations of the author, one of another member, and both photos.
    private static RecipeDetails Source(SourceKind source = SourceKind.Website) => new(
        5, "Satay", "Sweet and spicy.", RecipeTypes.Dinner | RecipeTypes.Lunch, 6, YieldUnit.People, 55, StepLayout.PrepFirst,
        source, "Satay Corner", source == SourceKind.Product ? "Satay Farm" : null, "https://example.com/satay", IsDraft: false, IsMine: false, "Mia", 3,
        [Line(Chicken), Line(Rice, "Side")],
        [new("Cut the chicken.", 10, true), new("Cook the rice.", 15, false)],
        [
            new("Vegan", [new(VariationChangeKind.Replace, 0, Line(Tofu))], [new("Fry the tofu.", 5, false, 1, null)]),
            new("No rice", [new(VariationChangeKind.LeaveOut, 1, null)], []),
        ],
        [new ContributedVariation(9, "Bo", false, false, false, new("Extra rice", [], []), [])],
        new PhotoInfo("dish", 800, 600, 200, 150, false),
        new PhotoInfo("box", 600, 800, 150, 200, false),
        Language: "en",
        SourceBarcode: source == SourceKind.Product ? "8710400000000" : null,
        Seasons: RecipeSeasons.Summer,
        Style: RecipeStyle.Fancy,
        Spice: RecipeSpice.Medium);

    private static RecipeEditor Copy(RecipeDetails source, RecipeDetails? shown = null, params int[] variations)
    {
        var editor = new RecipeEditor();
        editor.StartCopy(source, shown ?? source, variations, Original);
        return editor;
    }

    [Fact]
    public void Copy_StartsANewRecipeWithEveryFieldOfTheOriginal()
    {
        var editor = Copy(Source());

        Assert.Equal((null, 0, false), (editor.Id, editor.Version, editor.IsPublished));
        var (save, errors) = editor.ToSave();
        Assert.Empty(errors);
        Assert.Equal(
            ("Satay", "Sweet and spicy.", RecipeTypes.Dinner | RecipeTypes.Lunch, 6, YieldUnit.People, 55, StepLayout.PrepFirst),
            (save.Name, save.Description, save.Types, save.YieldAmount, save.YieldUnit, save.ReadyInMinutes, save.StepLayout));
        Assert.Equal((SourceKind.Website, "Satay Corner", "https://example.com/satay"), (save.SourceKind, save.SourceName, save.SourceLink));
        Assert.Equal((RecipeSeasons.Summer, RecipeStyle.Fancy, RecipeSpice.Medium, "en", 5), (save.Seasons, save.Style, save.Spice, save.Language, save.BasedOn));
        Assert.Equal([(2, null, "diced"), (3, "Side", "diced")], save.Ingredients.Select(line => (line.IngredientId!.Value, line.Section, line.Note)));
        Assert.Equal(["Cut the chicken.", "Cook the rice."], save.Steps.Select(step => step.Text));
    }

    [Fact]
    public void Copy_SavesNothing_AndBackGoesToTheOriginal_AlsoAfterTheEditorCloses()
    {
        var editor = Copy(Source());

        // It counts as typing, so the device keeps it, and nothing more.
        Assert.True(editor.Mark());
        Assert.Null(editor.Id);
        Assert.Equal(Original, editor.NewBackHref);
        editor.Close();
        Assert.Equal(Original, editor.NewBackHref);

        editor.StartNew();
        Assert.Equal("", editor.NewBackHref);
        Assert.Null(editor.ToSave().Save.BasedOn);
    }

    [Fact]
    public void Copy_OfTheTextOnScreen_TakesTheTranslationAndItsLanguage()
    {
        var other = RecipeText.Language == "en" ? "nl" : "en";
        var source = Source() with { Language = other };
        var translated = source with { Name = "Translated satay", Steps = [new("Translated step.", null, false)] };

        var shown = Copy(source, translated).ToSave().Save;

        Assert.Equal(("Translated satay", RecipeText.Language), (shown.Name, shown.Language));
        Assert.Equal("Translated step.", Assert.Single(shown.Steps).Text);
        // The line still names the original as it is.
        var editor = Copy(source, translated);
        Assert.Equal(new RecipeBasedOn(5, "Satay", "Mia", other), editor.Draft!.BasedOn);

        // After "Show original" the screen shows the original.
        var original = Copy(source).ToSave().Save;
        Assert.Equal(("Satay", other), (original.Name, original.Language));
    }

    [Fact]
    public void Copy_WithNoVariationTicked_TakesNone()
    {
        var save = Copy(Source()).ToSave().Save;

        Assert.Empty(save.Variations!);
    }

    [Fact]
    public void Copy_TakesOnlyTheTickedVariationsOfTheAuthor()
    {
        var (save, errors) = Copy(Source(), null, 1).ToSave();

        Assert.Empty(errors);
        var variation = Assert.Single(save.Variations!);
        Assert.Equal("No rice", variation.Name);
        Assert.Equal((VariationChangeKind.LeaveOut, 1), (variation.Changes[0].Kind, variation.Changes[0].FromLine!.Value));

        // Both ticked: both, and never the one another member added.
        Assert.Equal(["Vegan", "No rice"], Copy(Source(), null, 0, 1).ToSave().Save.Variations!.Select(v => v.Name));
    }

    [Theory]
    [InlineData(SourceKind.Website, false)]
    [InlineData(SourceKind.Product, true)]
    public void Copy_TakesNoPhoto_AndAProductAsksItsBoxPhoto(SourceKind source, bool asks)
    {
        var editor = Copy(Source(source));

        Assert.Null(editor.Dish.Current);
        Assert.Null(editor.Box.Current);
        Assert.False(editor.Dish.HasPending || editor.Box.HasPending);
        Assert.Equal(asks, editor.Draft!.BoxPhotoFromProduct);
        Assert.Equal(source == SourceKind.Product ? "8710400000000" : null, editor.ToSave().Save.SourceBarcode);
    }

    [Fact]
    public void Edit_OfACopy_KeepsItsLine_AndSendsTheOriginalsId()
    {
        var line = new RecipeBasedOn(5, "Satay", "Mia");
        var editor = new RecipeEditor();
        editor.Load(Source() with { IsMine = true, BasedOn = line });

        Assert.Equal(line, editor.Draft!.BasedOn);
        Assert.Equal(5, editor.ToSave().Save.BasedOn);
    }

    [Fact]
    public void StoredForm_KeepsTheLine_AndAFormOfAnOlderAppHasNone()
    {
        var store = RecipeKit.Device(out var storage);
        store.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(Copy(Source()).Draft!) });

        Assert.Equal(new RecipeBasedOn(5, "Satay", "Mia", "en"), RecipeKit.Device(storage).Find(-1)!.Form.ToDraft().BasedOn);

        var older = JsonNode.Parse(storage.Get(DeviceRecipeStore.Key)!)!;
        Assert.Equal(1, Remove(older, "basedOn"));
        storage.Set(DeviceRecipeStore.Key, older.ToJsonString());
        var read = RecipeKit.Device(storage).Find(-1)!.Form;
        Assert.Equal("Satay", read.Name);
        Assert.Null(read.ToDraft().BasedOn);
    }

    // Takes the property out wherever it stands, and returns how often it stood.
    private static int Remove(JsonNode? node, string property) => node switch
    {
        JsonObject item => (item.Remove(property) ? 1 : 0) + item.Sum(child => Remove(child.Value, property)),
        JsonArray list => list.Sum(child => Remove(child, property)),
        _ => 0,
    };

    [Fact]
    public async Task Copy_WaitingOnTheDevice_KeepsItsOriginal_ThroughAReloadANewSaveAndTheSend()
    {
        var kit = new OutboxKit();
        kit.Editor.StartCopy(Source(), Source(), [], Original);
        kit.Server.Answers.Enqueue(null);
        var (save, _) = kit.Editor.ToSave();
        var id = kit.Outbox.Keep(null, save, StoredForm.Of(kit.Editor.Draft!), version: 0, isPublished: false, importJobId: null);
        await kit.Outbox.SendAsync(id);

        // As after a reload: another editor gets what the device keeps, and saves it again.
        var editor = new RecipeEditor();
        editor.Restore(kit.Store.Find(id)!);
        Assert.Equal(5, editor.Draft!.BasedOn?.RecipeId);
        // The recipe page shows the line of a copy that only this device has.
        Assert.Equal(new RecipeBasedOn(5, "Satay", "Mia", "en"), (await kit.Copies.GetAsync(id)).Value!.BasedOn);
        editor.Draft.Name = "My satay";
        var (again, _) = editor.ToSave();
        kit.Outbox.Keep(id, again, StoredForm.Of(editor.Draft), version: 0, isPublished: false, importJobId: null);

        Assert.True((await kit.Outbox.SendAsync(id)).IsOk);

        // The create that got no answer goes again first, then the newer save, and both name the original.
        Assert.Equal(
            [(HttpMethod.Post, "Satay", 5), (HttpMethod.Post, "Satay", 5), (HttpMethod.Put, "My satay", 5)],
            kit.Server.Sent.Select(sent => (sent.Method, sent.Save.Name, sent.Save.BasedOn!.Value)));
    }

    [Fact]
    public void IsUntouchedCopy_IsTrueOnlyForAnUnsavedCopyNobodyChanged()
    {
        var editor = Copy(Source());
        Assert.True(editor.IsUntouchedCopy);
        Assert.True(editor.IsDroppedOnLeaveTo(Original));
        Assert.False(editor.IsDroppedOnLeaveTo("recipes/import"));
        Assert.False(editor.IsDroppedOnLeaveTo("recipes/6"));

        editor.Draft!.Name = "My own soup";
        Assert.False(editor.IsUntouchedCopy);

        editor = Copy(Source());
        editor.Dish.Pick("handle", "preview", 800, 600);
        Assert.False(editor.IsUntouchedCopy);

        editor = Copy(Source());
        editor.KeptAs(-1);
        Assert.False(editor.IsUntouchedCopy);

        editor.StartNew();
        Assert.False(editor.IsUntouchedCopy);
    }

    [Fact]
    public void Copy_TypedAndNeverSaved_KeepsItsLineAndItsWayBack_AfterAReload()
    {
        var kit = new OutboxKit();
        kit.Editor.StartCopy(Source(), Source(), [], Original);
        kit.Outbox.KeepTyping();

        var editor = new RecipeEditor();
        editor.Restore(kit.Store.Find(DeviceRecipe.Typing)!);

        Assert.Equal(5, editor.Draft!.BasedOn?.RecipeId);
        Assert.Equal("recipes/5", editor.NewBackHref);
    }
}
