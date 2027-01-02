using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Translations;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Import;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// The recipe actions behind the API: who may see and change a recipe, the rules, the stale check,
/// and finding or adding catalogue ingredients. A draft is seen only by its author; a published
/// recipe by every member. Only the author publishes a recipe. The author and the admin save, delete and restore a
/// published one, the admin also someone else's.
/// </summary>
/// <remarks>
/// It reads and writes through <see cref="RSipeDbContext"/> directly: EF Core is the repository here,
/// and the tests run it on an in-memory SQLite database. The class is in five files, by topic: this one (one recipe,
/// the catalogue, loading), <c>RecipeOrchestrator.List.cs</c> (the list, search and filters),
/// <c>RecipeOrchestrator.Save.cs</c> (create, save, publish, delete), <c>RecipeOrchestrator.History.cs</c> (the older
/// versions) and <c>RecipeOrchestrator.Lines.cs</c> (finding the ingredient of each line). Who may see a recipe is
/// <see cref="RecipeVisibility"/>, and the mapping to what the API sends is <see cref="RecipeMapping"/>.
/// </remarks>
public sealed partial class RecipeOrchestrator(RSipeDbContext database, TranslationWake wake, TimeProvider clock, RequestLimits limits)
{
    public async Task<RecipeResult> GetAsync(int id, int me, bool admin, CancellationToken cancellationToken)
    {
        var recipe = await LoadAsync(id, cancellationToken, tracking: false);
        if (recipe is null || !RecipeVisibility.CanSee(recipe, me))
            return RecipeResult.Of(RecipeOutcome.NotFound);

        var pinned = await database.RecipePins.AnyAsync(pin => pin.RecipeId == id && pin.UserId == me, cancellationToken);
        // A recipe of the caller's own is on their list already, so it is never "added".
        var added = recipe.AuthorId != me && await database.RecipeAdds.AnyAsync(add => add.RecipeId == id && add.UserId == me, cancellationToken);
        var replaced = await database.IngredientReplacements.AsNoTracking()
            .Where(note => note.RecipeId == id && note.UserId == me)
            .OrderBy(note => note.Id)
            .Select(note => new IngredientReplaced(note.Was, note.Now, note.ContributionId))
            .ToListAsync(cancellationToken);
        // The contributed variations go out best rated first. The order is set before the translated copies are made
        // from these details. A recipe with fewer than two contributions needs no ratings query.
        var contributionRatings = recipe.Contributions.Count > 1
            ? await RecipeRatingOrchestrator.ReadByContributionAsync(database, [id], cancellationToken)
            : null;
        // The pin and the add go in first: the translated copies are made from these details.
        var details = RecipeMapping.ToDetails(recipe, me, admin, contributionRatings) with { IsPinned = pinned, IsAdded = added, ReplacedIngredients = replaced.Count == 0 ? null : replaced };
        var translated = await StoredTranslations.BuildAsync(database, recipe, details, cancellationToken);
        // Set after the translated copies are made, so the notes and the ratings go out once and stay in the writer's words.
        var notes = await PersonalNoteOrchestrator.ReadAsync(database, id, me, cancellationToken);
        var ratings = recipe.PublishedAt is null ? null : await RecipeRatingOrchestrator.ReadAsync(database, id, me, cancellationToken);
        return new RecipeResult(RecipeOutcome.Ok, details with
        {
            Translated = translated,
            Notes = notes.Length == 0 ? null : notes,
            Ratings = ratings,
        }, []);
    }

    /// <summary>
    /// The catalogue for the ingredient picker: id, names, diet, allergens and pack size. An ingredient shows when its labels
    /// are checked (the seed list counts as checked), a published recipe uses it, or a recipe of
    /// the caller uses it. So a new ingredient typed in someone else's draft stays hidden until a
    /// published recipe uses it.
    /// </summary>
    public Task<IngredientName[]> ListIngredientsAsync(int me, CancellationToken cancellationToken) =>
        VisibleIngredients(me)
            .AsNoTracking()
            .OrderBy(i => i.Id)
            .Select(RecipeMapping.NameExpression)
            .ToArrayAsync(cancellationToken);

    /// <summary>The checked ingredient names that an AI import may pick. Member-added, unchecked names stay out.</summary>
    public Task<IngredientName[]> ListCheckedIngredientsAsync(CancellationToken cancellationToken) =>
        database.Ingredients
            .AsNoTracking()
            .Where(i => i.LabelsVerified)
            .OrderBy(i => i.Id)
            .Select(RecipeMapping.NameExpression)
            .ToArrayAsync(cancellationToken);

    /// <summary>
    /// The grams in a cup of each ingredient that has a value, for the import's US units. Only the seed file sets
    /// the value, and a member's own ingredient never has one.
    /// </summary>
    public Task<GramsPerCup[]> ListGramsPerCupAsync(CancellationToken cancellationToken) =>
        database.Ingredients
            .AsNoTracking()
            .Where(i => i.GramsPerCup != null)
            .OrderBy(i => i.Id)
            .Select(i => new GramsPerCup(i.Id, i.GramsPerCup!.Value))
            .ToArrayAsync(cancellationToken);

    // The catalogue rule: the picker and the lookup by id share it, so a hidden ingredient's names
    // can't be read by guessing its id.
    internal IQueryable<Ingredient> VisibleIngredients(int me) => VisibleIngredients(database, me);

    /// <summary>The same, for another orchestrator with its own context.</summary>
    internal static IQueryable<Ingredient> VisibleIngredients(RSipeDbContext database, int me)
    {
        var recipes = RecipeVisibility.Visible(database.Recipes, me);
        return database.Ingredients.Where(i => i.LabelsVerified
            || database.Set<RecipeIngredient>().Any(line => line.IngredientId == i.Id && recipes.Any(r => r.Id == line.RecipeId))
            || database.Set<VariationChange>().Any(change => change.IngredientId == i.Id
                && database.Set<Variation>().Any(variation => variation.Id == change.VariationId && recipes.Any(r => r.Id == variation.RecipeId)))
            || database.Set<ContributionChange>().Any(change => change.IngredientId == i.Id
                && database.Contributions.Any(contribution => contribution.Id == change.ContributionId && recipes.Any(r => r.Id == contribution.RecipeId))));
    }

    // Someone else's draft counts as not found; someone else's published recipe as not theirs to change.
    private static RecipeResult? Refuse(Recipe? recipe, int me) =>
        recipe is null || !RecipeVisibility.CanSee(recipe, me) ? RecipeResult.Of(RecipeOutcome.NotFound)
        : recipe.AuthorId != me ? RecipeResult.Of(RecipeOutcome.NotAuthor)
        : null;

    // For what the admin may do to another member's published recipe too: save, delete and the older versions. Another
    // member's draft stays not found, for the admin too.
    private static RecipeResult? RefuseUnlessAdmin(Recipe? recipe, int me, bool admin) =>
        Refuse(recipe, me) is { } refused && !(admin && refused.Outcome == RecipeOutcome.NotAuthor) ? refused : null;

    internal async Task<Recipe?> LoadAsync(int id, CancellationToken cancellationToken, bool tracking)
    {
        var query = RecipeVisibility.WithDetails(database.Recipes)
            .Include(r => r.Variations).ThenInclude(variation => variation.Changes).ThenInclude(change => change.Ingredient)
            .Include(r => r.Variations).ThenInclude(variation => variation.Steps)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Creator)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Changes).ThenInclude(change => change.Ingredient)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Changes).ThenInclude(change => change.WasIngredient)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Steps);
        var recipe = await (tracking ? query : query.AsNoTracking()).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (recipe is not null)
        {
            recipe.BasedOn = await RecipeOrigins.ReadAsync(database, id, cancellationToken);
        }
        return recipe;
    }

    // Two saves at the same time: the version check in the UPDATE lets only the first through.
    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
