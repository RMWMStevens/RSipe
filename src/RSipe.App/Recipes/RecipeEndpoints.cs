using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Security;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Recipes;

/// <summary>
/// The recipe API under <c>/api/v1/recipes</c>. Every call needs a signed-in member. A draft is seen
/// only by its author; a published recipe by every member. Only the author saves, publishes or
/// deletes a recipe.
/// </summary>
public static class RecipeEndpoints
{
    public static IEndpointRouteBuilder MapRecipeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var recipes = endpoints.MapGroup(RecipePaths.Recipes).AddEndpointFilter<RequireMemberFilter>();
        recipes.MapGet("", ListAsync);
        recipes.MapGet("{id:int}", GetAsync);
        recipes.MapPost("", CreateAsync);
        recipes.MapPut("{id:int}", SaveAsync);
        recipes.MapPost("{id:int}/publish", PublishAsync);
        recipes.MapDelete("{id:int}", DeleteAsync);

        endpoints.MapGroup(RecipePaths.Ingredients).AddEndpointFilter<RequireMemberFilter>()
            .MapGet("", ListIngredientsAsync);

        return endpoints;
    }

    // Every published recipe and the caller's own drafts, newest first: by publish time, and by
    // creation time for a draft.
    private static async Task<JsonHttpResult<RecipeSummary[]>> ListAsync(
        HttpContext context, RSipeDbContext database, CancellationToken cancellationToken)
    {
        var me = Members.Id(context.User);
        var recipes = await database.Recipes.AsNoTracking()
            .Where(r => r.PublishedAt != null || r.AuthorId == me)
            .OrderByDescending(r => r.PublishedAt ?? r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => new RecipeSummary(
                r.Id,
                r.Name,
                r.Types,
                r.ReadyInMinutes,
                r.Author.DisplayName == "" ? null : r.Author.DisplayName,
                r.PublishedAt == null,
                r.AuthorId == me))
            .ToArrayAsync(cancellationToken);

        return TypedResults.Json(recipes, RSipeJsonContext.Default.RecipeSummaryArray);
    }

    private static async Task<IResult> GetAsync(int id, HttpContext context, RSipeDbContext database, CancellationToken cancellationToken)
    {
        var me = Members.Id(context.User);
        var recipe = await LoadAsync(database, id, cancellationToken);
        if (recipe is null || !CanSee(recipe, me))
            return TypedResults.NotFound();

        return Details(recipe, me);
    }

    private static async Task<IResult> CreateAsync(HttpContext context, RSipeDbContext database, CancellationToken cancellationToken)
    {
        var me = Members.Id(context.User);
        var save = await ReadBodyAsync(context.Request, cancellationToken);
        if (save is null)
            return BodyNotARecipe();

        var errors = RecipeRules.CheckSave(save);
        if (errors.Count > 0)
            return Problem(errors);

        var (lines, lineErrors) = await ResolveLinesAsync(database, save.Ingredients, cancellationToken);
        if (lineErrors.Count > 0)
            return Problem(lineErrors);

        var now = DateTime.UtcNow;
        var recipe = new Recipe { AuthorId = me, CreatedAt = now, UpdatedAt = now, Version = 1 };
        Apply(recipe, save, lines);
        database.Recipes.Add(recipe);
        await database.SaveChangesAsync(cancellationToken);

        recipe = await LoadAsync(database, recipe.Id, cancellationToken);
        return TypedResults.Json(
            ToDetails(recipe!, me),
            RSipeJsonContext.Default.RecipeDetails,
            statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> SaveAsync(int id, HttpContext context, RSipeDbContext database, CancellationToken cancellationToken)
    {
        var me = Members.Id(context.User);
        var recipe = await LoadAsync(database, id, cancellationToken, tracking: true);
        if (recipe is null || !CanSee(recipe, me))
            return TypedResults.NotFound();
        if (recipe.AuthorId != me)
            return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);

        var save = await ReadBodyAsync(context.Request, cancellationToken);
        if (save is null)
            return BodyNotARecipe();
        if (save.Version != recipe.Version)
            return Stale();

        // A published recipe keeps to the publish rules, so it never ends up without a type,
        // an ingredient or a step.
        var errors = recipe.PublishedAt is null ? RecipeRules.CheckSave(save) : RecipeRules.CheckPublish(save);
        if (errors.Count > 0)
            return Problem(errors);

        var (lines, lineErrors) = await ResolveLinesAsync(database, save.Ingredients, cancellationToken);
        if (lineErrors.Count > 0)
            return Problem(lineErrors);

        Apply(recipe, save, lines);
        recipe.Version++;
        recipe.UpdatedAt = DateTime.UtcNow;
        if (!await TrySaveAsync(database, cancellationToken))
            return Stale();

        return Details(recipe, me);
    }

    private static async Task<IResult> PublishAsync(int id, HttpContext context, RSipeDbContext database, CancellationToken cancellationToken)
    {
        var me = Members.Id(context.User);
        var recipe = await LoadAsync(database, id, cancellationToken, tracking: true);
        if (recipe is null || !CanSee(recipe, me))
            return TypedResults.NotFound();
        if (recipe.AuthorId != me)
            return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);

        if (recipe.PublishedAt is null)
        {
            var errors = RecipeRules.CheckPublish(ToSave(recipe));
            if (errors.Count > 0)
                return Problem(errors);

            var now = DateTime.UtcNow;
            recipe.PublishedAt = now;
            recipe.UpdatedAt = now;
            recipe.Version++;
            if (!await TrySaveAsync(database, cancellationToken))
                return Stale();
        }

        return Details(recipe, me);
    }

    private static async Task<IResult> DeleteAsync(int id, HttpContext context, RSipeDbContext database, CancellationToken cancellationToken)
    {
        var me = Members.Id(context.User);
        var recipe = await database.Recipes.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (recipe is null || !CanSee(recipe, me))
            return TypedResults.NotFound();
        if (recipe.AuthorId != me)
            return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);

        database.Recipes.Remove(recipe);
        await database.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<JsonHttpResult<IngredientName[]>> ListIngredientsAsync(RSipeDbContext database, CancellationToken cancellationToken)
    {
        var ingredients = await database.Ingredients.AsNoTracking()
            .OrderBy(i => i.Id)
            .Select(i => new IngredientName(i.Id, i.NameNl, i.PluralNl, i.NameEn, i.PluralEn))
            .ToArrayAsync(cancellationToken);

        return TypedResults.Json(ingredients, RSipeJsonContext.Default.IngredientNameArray);
    }

    private static bool CanSee(Recipe recipe, int me) => recipe.PublishedAt is not null || recipe.AuthorId == me;

    private static async Task<Recipe?> LoadAsync(RSipeDbContext database, int id, CancellationToken cancellationToken, bool tracking = false)
    {
        var query = database.Recipes
            .Include(r => r.Author)
            .Include(r => r.Ingredients).ThenInclude(line => line.Ingredient)
            .Include(r => r.Steps)
            .AsSplitQuery();
        return await (tracking ? query : query.AsNoTracking()).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    // Returns null for a body that is not JSON of a recipe.
    private static async Task<RecipeSave?> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
            return null;

        try
        {
            return await JsonSerializer.DeserializeAsync(request.Body, RSipeJsonContext.Default.RecipeSave, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Finds each line's catalogue ingredient: by id, or by name for a new one. A new name reuses an
    // ingredient with the same normalized name in either language, else becomes a new ingredient.
    private static async Task<(List<RecipeIngredient> Lines, List<RuleError> Errors)> ResolveLinesAsync(
        RSipeDbContext database, IReadOnlyList<RecipeIngredientSave> saves, CancellationToken cancellationToken)
    {
        var ids = saves.Where(s => s.IngredientId is not null).Select(s => s.IngredientId!.Value).Distinct().ToArray();
        var byId = await database.Ingredients.Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, cancellationToken);

        var newNames = saves.Where(s => s.IngredientId is null)
            .Select(s => TextNormalizer.Normalize(s.NewIngredientName!))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var known = await database.Ingredients
            .Where(i => newNames.Contains(i.NameNlNormalized!) || newNames.Contains(i.NameEnNormalized!))
            .ToListAsync(cancellationToken);
        var byName = new Dictionary<string, Ingredient>(StringComparer.Ordinal);
        foreach (var ingredient in known)
        {
            if (ingredient.NameNlNormalized is { } dutch)
                byName.TryAdd(dutch, ingredient);
            if (ingredient.NameEnNormalized is { } english)
                byName.TryAdd(english, ingredient);
        }

        var lines = new List<RecipeIngredient>(saves.Count);
        var errors = new List<RuleError>();
        for (var index = 0; index < saves.Count; index++)
        {
            var save = saves[index];
            Ingredient ingredient;
            if (save.IngredientId is { } ingredientId)
            {
                if (!byId.TryGetValue(ingredientId, out ingredient!))
                {
                    errors.Add(new RuleError($"ingredients[{index}].ingredient", RecipeRule.UnknownValue));
                    continue;
                }
            }
            else
            {
                var name = save.NewIngredientName!.Trim();
                var normalized = TextNormalizer.Normalize(name);
                if (!byName.TryGetValue(normalized, out ingredient!))
                {
                    ingredient = save.NewIngredientLanguage == "nl"
                        ? new Ingredient { NameNl = name, NameNlNormalized = normalized }
                        : new Ingredient { NameEn = name, NameEnNormalized = normalized };
                    byName[normalized] = ingredient;
                }
            }

            lines.Add(new RecipeIngredient
            {
                Position = index,
                Amount = save.Amount,
                Unit = save.Unit,
                Ingredient = ingredient,
                Section = Blank(save.Section),
                Note = Blank(save.Note),
                DontScale = save.DontScale,
            });
        }

        return (lines, errors);
    }

    private static void Apply(Recipe recipe, RecipeSave save, List<RecipeIngredient> lines)
    {
        recipe.Name = save.Name.Trim();
        recipe.NameNormalized = TextNormalizer.Normalize(recipe.Name);
        recipe.Description = Blank(save.Description);
        recipe.Types = save.Types;
        recipe.YieldAmount = save.YieldAmount;
        recipe.YieldUnit = save.YieldUnit;
        recipe.ReadyInMinutes = save.ReadyInMinutes;
        recipe.StepLayout = save.StepLayout;
        recipe.SourceKind = save.SourceKind;
        recipe.SourceName = save.SourceKind is SourceKind.Website or SourceKind.Product ? Blank(save.SourceName) : null;
        recipe.SourceBrand = save.SourceKind is SourceKind.Product ? Blank(save.SourceBrand) : null;
        recipe.SourceLink = save.SourceKind is SourceKind.Website or SourceKind.Product ? Blank(save.SourceLink) : null;

        recipe.Ingredients.Clear();
        recipe.Ingredients.AddRange(lines);
        recipe.Steps.Clear();
        recipe.Steps.AddRange(save.Steps.Select((step, index) => new Step
        {
            Position = index,
            Text = step.Text.Trim(),
            DurationMinutes = step.DurationMinutes,
            IsPrep = step.IsPrep,
        }));
    }

    // Two saves at the same time: the version check in the UPDATE lets only the first through.
    private static async Task<bool> TrySaveAsync(RSipeDbContext database, CancellationToken cancellationToken)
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

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static RecipeSave ToSave(Recipe recipe) => new(
        recipe.Name,
        recipe.Description,
        recipe.Types,
        recipe.YieldAmount,
        recipe.YieldUnit,
        recipe.ReadyInMinutes,
        recipe.StepLayout,
        recipe.SourceKind,
        recipe.SourceName,
        recipe.SourceBrand,
        recipe.SourceLink,
        recipe.Version,
        recipe.Ingredients.OrderBy(line => line.Position)
            .Select(line => new RecipeIngredientSave(line.Amount, line.Unit, line.IngredientId, null, null, line.Section, line.Note, line.DontScale))
            .ToArray(),
        recipe.Steps.OrderBy(step => step.Position).Select(step => new RecipeStep(step.Text, step.DurationMinutes, step.IsPrep)).ToArray());

    private static RecipeDetails ToDetails(Recipe recipe, int me) => new(
        recipe.Id,
        recipe.Name,
        recipe.Description,
        recipe.Types,
        recipe.YieldAmount,
        recipe.YieldUnit,
        recipe.ReadyInMinutes,
        recipe.StepLayout,
        recipe.SourceKind,
        recipe.SourceName,
        recipe.SourceBrand,
        recipe.SourceLink,
        recipe.PublishedAt is null,
        recipe.AuthorId == me,
        recipe.Author.DisplayName.Length > 0 ? recipe.Author.DisplayName : null,
        recipe.Version,
        recipe.Ingredients.OrderBy(line => line.Position)
            .Select(line => new RecipeIngredientLine(
                line.Amount,
                line.Unit,
                new IngredientName(line.Ingredient.Id, line.Ingredient.NameNl, line.Ingredient.PluralNl, line.Ingredient.NameEn, line.Ingredient.PluralEn),
                line.Section,
                line.Note,
                line.DontScale))
            .ToArray(),
        recipe.Steps.OrderBy(step => step.Position).Select(step => new RecipeStep(step.Text, step.DurationMinutes, step.IsPrep)).ToArray());

    private static JsonHttpResult<RecipeDetails> Details(Recipe recipe, int me) =>
        TypedResults.Json(ToDetails(recipe, me), RSipeJsonContext.Default.RecipeDetails);

    private static ValidationProblem Problem(IEnumerable<RuleError> errors) =>
        TypedResults.ValidationProblem(errors
            .GroupBy(error => error.Field, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(error => error.Rule.ToString()).Distinct().ToArray(), StringComparer.Ordinal));

    private static ProblemHttpResult BodyNotARecipe() =>
        TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a recipe in JSON.");

    private static ProblemHttpResult Stale() =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The recipe changed since this version.");
}
