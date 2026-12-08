using Microsoft.EntityFrameworkCore;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.DAL;

public sealed class RSipeDbContext(DbContextOptions<RSipeDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Ingredient> Ingredients => Set<Ingredient>();

    public DbSet<Recipe> Recipes => Set<Recipe>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(User.DisplayNameMax);
        });

        modelBuilder.Entity<Ingredient>(ingredient =>
        {
            ingredient.Property(i => i.NameNl).HasMaxLength(RecipeRules.IngredientNameMax);
            ingredient.Property(i => i.PluralNl).HasMaxLength(RecipeRules.IngredientNameMax);
            ingredient.Property(i => i.NameEn).HasMaxLength(RecipeRules.IngredientNameMax);
            ingredient.Property(i => i.PluralEn).HasMaxLength(RecipeRules.IngredientNameMax);
            ingredient.Property(i => i.NameNlNormalized).HasMaxLength(RecipeRules.IngredientNameMax);
            ingredient.Property(i => i.NameEnNormalized).HasMaxLength(RecipeRules.IngredientNameMax);
            ingredient.HasIndex(i => i.NameNlNormalized).IsUnique();
            ingredient.HasIndex(i => i.NameEnNormalized).IsUnique();
            ingredient.ToTable(table => table.HasCheckConstraint(
                "CK_Ingredients_HasName", "\"NameNl\" IS NOT NULL OR \"NameEn\" IS NOT NULL"));
        });

        modelBuilder.Entity<Recipe>(recipe =>
        {
            recipe.Property(r => r.Name).HasMaxLength(RecipeRules.NameMax);
            recipe.Property(r => r.NameNormalized).HasMaxLength(RecipeRules.NameMax);
            recipe.Property(r => r.Description).HasMaxLength(RecipeRules.DescriptionMax);
            recipe.Property(r => r.SourceName).HasMaxLength(RecipeRules.SourceNameMax);
            recipe.Property(r => r.SourceBrand).HasMaxLength(RecipeRules.SourceNameMax);
            recipe.Property(r => r.SourceLink).HasMaxLength(RecipeRules.SourceLinkMax);
            recipe.Property(r => r.Version).IsConcurrencyToken();
            recipe.HasOne(r => r.Author).WithMany().HasForeignKey(r => r.AuthorId).OnDelete(DeleteBehavior.Restrict);
            recipe.HasMany(r => r.Ingredients).WithOne().HasForeignKey(line => line.RecipeId).OnDelete(DeleteBehavior.Cascade);
            recipe.HasMany(r => r.Steps).WithOne().HasForeignKey(step => step.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeIngredient>(line =>
        {
            line.ToTable("RecipeIngredients");
            line.Property(l => l.Section).HasMaxLength(RecipeRules.SectionMax);
            line.Property(l => l.Note).HasMaxLength(RecipeRules.NoteMax);
            line.HasOne(l => l.Ingredient).WithMany().HasForeignKey(l => l.IngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Step>(step =>
        {
            step.ToTable("Steps");
            step.Property(s => s.Text).HasMaxLength(RecipeRules.StepTextMax);
        });
    }
}
