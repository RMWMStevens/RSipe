using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Products;
using RSipe.Lib.Text;

namespace RSipe.App.Products;

/// <summary>
/// The product actions behind the API: what a box is (name, brand and allergens from Open Food Facts), its cooking time that every
/// member shares, and the recipes that name its barcode. A lookup limit per member keeps the app under Open Food Facts' limit.
/// </summary>
public sealed class ProductOrchestrator(RSipeDbContext database, ProductLookups lookups, RequestLimits limits, TimeProvider clock)
{
    /// <summary>The most cooking time changes one member makes in an hour.</summary>
    public const int TimeChangesPerHour = 60;

    /// <summary>The most recipes the product page lists.</summary>
    public const int RecipesMax = 50;

    private static readonly TimeSpan LookupWindow = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan TimeWindow = TimeSpan.FromHours(1);

    /// <summary>
    /// Returns the box with this barcode. When Open Food Facts cannot be asked, the answer still holds the shared cooking time and the
    /// recipes, and says the details are not available.
    /// </summary>
    public async Task<ProductResult> GetAsync(string text, int me, CancellationToken cancellationToken)
    {
        if (!Barcode.TryNormalize(text, out var barcode))
            return ProductResult.Of(ProductOutcome.InvalidBarcode);

        if (limits.TryCount($"product:{me}", ProductRules.LookupsPerMinute, LookupWindow) is { } wait)
            return new ProductResult(ProductOutcome.TooMany, Wait: wait);

        var lookup = await lookups.LookupAsync(barcode, cancellationToken);
        var stored = await database.ProductTimes.AsNoTracking().Where(p => p.Barcode == barcode).FirstOrDefaultAsync(cancellationToken);
        var recipes = await RecipeVisibility.Visible(database.Recipes.AsNoTracking(), me)
            .Where(r => r.SourceBarcode == barcode)
            .OrderBy(r => r.NameNormalized)
            .Select(r => new ProductRecipe(r.Id, r.Name, r.PublishedAt == null))
            .Take(RecipesMax)
            .ToListAsync(cancellationToken);

        var info = lookup.Product;
        var details = new ProductDetails(
            barcode,
            lookup.Status == ProductLookupStatus.Found,
            lookup.Status == ProductLookupStatus.Unavailable,
            info?.Name,
            info?.Brand,
            info?.Allergens ?? [],
            info?.HasPhoto ?? false,
            stored?.CookingMinutes,
            stored?.Name,
            recipes);
        return new ProductResult(ProductOutcome.Ok, details);
    }

    /// <summary>
    /// Sets or changes the cooking time of the box, for every member. The newest write wins. The name is kept only when the call
    /// has one: it is for a box Open Food Facts does not know.
    /// </summary>
    public async Task<ProductResult> SetTimeAsync(string text, ProductTimeSave save, int me, CancellationToken cancellationToken)
    {
        if (!Barcode.TryNormalize(text, out var barcode))
            return ProductResult.Of(ProductOutcome.InvalidBarcode);

        var name = InvisibleText.ToStored(save.Name);
        if (!ProductRules.IsValidMinutes(save.Minutes) || name is { Length: > ProductRules.NameMax } || (name is not null && TextNormalizer.ReplaceControls(name) != name))
            return ProductResult.Of(ProductOutcome.InvalidTime);

        if (ProductRules.FindContactInName(name) is not null)
            return ProductResult.Of(ProductOutcome.ContactInName);

        if (limits.TryCount($"product-time:{me}", TimeChangesPerHour, TimeWindow) is { } wait)
            return new ProductResult(ProductOutcome.TooMany, Wait: wait);

        var now = clock.GetUtcNow().UtcDateTime;
        if (await UpdateAsync(barcode, save.Minutes, name, now, cancellationToken) == 0)
        {
            database.ProductTimes.Add(new ProductTime { Barcode = barcode, CookingMinutes = save.Minutes, Name = name, UpdatedAt = now });
            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (DatabaseExtensions.IsConstraintError(exception))
            {
                // Two members saved the first time together: the unique index refused this row, so this call updates the other one.
                database.ChangeTracker.Clear();
                if (await UpdateAsync(barcode, save.Minutes, name, now, cancellationToken) == 0)
                {
                    throw new InvalidOperationException("The product time row of a barcode was refused as a duplicate, but no row was found to update.");
                }
            }
        }

        return ProductResult.Of(ProductOutcome.Ok);
    }

    private Task<int> UpdateAsync(string barcode, int minutes, string? name, DateTime now, CancellationToken cancellationToken) =>
        database.ProductTimes.Where(p => p.Barcode == barcode).ExecuteUpdateAsync(
            set => set
                .SetProperty(p => p.CookingMinutes, minutes)
                .SetProperty(p => p.Name, p => name ?? p.Name)
                .SetProperty(p => p.UpdatedAt, now),
            cancellationToken);
}
