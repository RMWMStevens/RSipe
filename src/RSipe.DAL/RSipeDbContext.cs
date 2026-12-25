using Microsoft.EntityFrameworkCore;
using RSipe.DAL.Entities;
using RSipe.Lib.Accounts;
using RSipe.Lib.AtHome;
using RSipe.Lib.Photos;
using RSipe.Lib.Products;
using RSipe.Lib.Push;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;
using RSipe.Lib.Week;

namespace RSipe.DAL;

public sealed class RSipeDbContext(DbContextOptions<RSipeDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Ingredient> Ingredients => Set<Ingredient>();

    public DbSet<NevoFood> NevoFoods => Set<NevoFood>();

    public DbSet<Recipe> Recipes => Set<Recipe>();

    public DbSet<Contribution> Contributions => Set<Contribution>();

    public DbSet<RecipeOrigin> RecipeOrigins => Set<RecipeOrigin>();

    public DbSet<ShareLink> ShareLinks => Set<ShareLink>();

    public DbSet<RecipePhoto> RecipePhotos => Set<RecipePhoto>();

    public DbSet<ProductTime> ProductTimes => Set<ProductTime>();

    public DbSet<Invite> Invites => Set<Invite>();

    public DbSet<JoinRequest> JoinRequests => Set<JoinRequest>();

    public DbSet<SignInCode> SignInCodes => Set<SignInCode>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<SentMail> SentMails => Set<SentMail>();

    public DbSet<FoodRule> FoodRules => Set<FoodRule>();

    public DbSet<RecipeView> RecipeViews => Set<RecipeView>();

    public DbSet<RecipePin> RecipePins => Set<RecipePin>();

    public DbSet<RecipeAdd> RecipeAdds => Set<RecipeAdd>();

    public DbSet<RecipeNote> RecipeNotes => Set<RecipeNote>();

    public DbSet<RecipeRating> RecipeRatings => Set<RecipeRating>();

    public DbSet<CookedMeal> CookedMeals => Set<CookedMeal>();

    public DbSet<RecipeRevision> RecipeRevisions => Set<RecipeRevision>();

    public DbSet<Group> Groups => Set<Group>();

    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();

    public DbSet<GroupFoodRule> GroupFoodRules => Set<GroupFoodRule>();

    public DbSet<TextTranslation> TextTranslations => Set<TextTranslation>();

    public DbSet<IngredientSwap> IngredientSwaps => Set<IngredientSwap>();

    public DbSet<RemovedIngredient> RemovedIngredients => Set<RemovedIngredient>();

    public DbSet<IngredientReplacement> IngredientReplacements => Set<IngredientReplacement>();

    public DbSet<PlannedMeal> PlannedMeals => Set<PlannedMeal>();

    public DbSet<PlannedMealFrozen> PlannedMealFrozen => Set<PlannedMealFrozen>();

    public DbSet<PlannedMealGuestIngredient> PlannedMealGuestIngredients => Set<PlannedMealGuestIngredient>();

    public DbSet<AtHomeRow> AtHomeItems => Set<AtHomeRow>();

    public DbSet<DayEntryRow> DayEntries => Set<DayEntryRow>();

    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();

    public DbSet<PushKey> PushKeys => Set<PushKey>();

    public DbSet<ImportJob> ImportJobs => Set<ImportJob>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // SHA-256 in hex.
        const int HashLength = 64;

        modelBuilder.Entity<PushSubscription>(subscription =>
        {
            subscription.Property(s => s.Endpoint).HasMaxLength(PushRules.EndpointMax);
            subscription.Property(s => s.P256dh).HasMaxLength(100);
            subscription.Property(s => s.Auth).HasMaxLength(32);
            subscription.Property(s => s.Language).HasMaxLength(2);
            // One subscription per signed-in device, and a browser's address belongs to one of them.
            subscription.HasIndex(s => s.SessionId).IsUnique();
            subscription.HasIndex(s => s.Endpoint).IsUnique();
            subscription.HasOne<Session>().WithMany().HasForeignKey(s => s.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(User.DisplayNameMax);
            user.Property(u => u.Email).HasMaxLength(EmailAddress.MaxLength);
            user.HasIndex(u => u.Email).IsUnique().HasFilter("\"Email\" IS NOT NULL");
        });

        modelBuilder.Entity<Invite>(invite =>
        {
            invite.Property(i => i.Name).HasMaxLength(SignInRules.NameMax);
            invite.Property(i => i.Email).HasMaxLength(EmailAddress.MaxLength);
            // One open invite per address.
            invite.HasIndex(i => i.Email).IsUnique().HasFilter("\"UserId\" IS NULL");
            invite.HasOne<User>().WithMany().HasForeignKey(i => i.InvitedById).OnDelete(DeleteBehavior.Restrict);
            invite.HasOne<User>().WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<JoinRequest>(request =>
        {
            request.Property(r => r.Name).HasMaxLength(SignInRules.NameMax);
            request.Property(r => r.Email).HasMaxLength(EmailAddress.MaxLength);
            request.Property(r => r.Note).HasMaxLength(JoinRequestRules.NoteMax);
            request.Property(r => r.Knows).HasMaxLength(SignInRules.NameMax);
            // One waiting request per address, also when two arrive at once.
            request.HasIndex(r => r.Email).IsUnique();
        });

        modelBuilder.Entity<SignInCode>(code =>
        {
            code.Property(c => c.EmailHash).HasMaxLength(HashLength).IsFixedLength();
            code.Property(c => c.CodeHash).HasMaxLength(HashLength).IsFixedLength();
            code.HasIndex(c => new { c.EmailHash, c.CreatedAt });
            code.HasIndex(c => c.CreatedAt);
        });

        modelBuilder.Entity<Session>(session =>
        {
            session.Property(s => s.TokenHash).HasMaxLength(HashLength).IsFixedLength();
            session.HasIndex(s => s.TokenHash).IsUnique();
            session.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FoodRule>(rule =>
        {
            // An ingredient is in at most one rule of a member, and an allergen too.
            rule.HasIndex(r => new { r.UserId, r.IngredientId }).IsUnique().HasFilter("\"IngredientId\" IS NOT NULL");
            rule.HasIndex(r => new { r.UserId, r.Allergen }).IsUnique().HasFilter("\"Allergen\" IS NOT NULL");
            // Kind 3 is an allergen rule, 1 and 2 are ingredient rules: each row holds exactly what its kind needs.
            rule.ToTable(table => table.HasCheckConstraint(
                "CK_FoodRules_Kind",
                "(\"Kind\" = 3 AND \"Allergen\" IS NOT NULL AND \"IngredientId\" IS NULL) OR (\"Kind\" IN (1, 2) AND \"IngredientId\" IS NOT NULL AND \"Allergen\" IS NULL)"));
            rule.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            rule.HasOne<Ingredient>().WithMany().HasForeignKey(r => r.IngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SentMail>(mail =>
        {
            mail.HasIndex(m => m.SentAt);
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
            ingredient.HasOne(i => i.Nevo).WithMany().HasForeignKey(i => i.NevoCode).OnDelete(DeleteBehavior.Restrict);
            ingredient.Navigation(i => i.Nevo).AutoInclude();
            ingredient.ToTable(table => table.HasCheckConstraint(
                "CK_Ingredients_HasName", "\"NameNl\" IS NOT NULL OR \"NameEn\" IS NOT NULL"));
        });

        modelBuilder.Entity<NevoFood>(food =>
        {
            food.HasKey(f => f.Code);
            food.Property(f => f.Code).ValueGeneratedNever();
            food.Property(f => f.NameNl).HasMaxLength(200);
            food.Property(f => f.NameEn).HasMaxLength(200);
        });

        modelBuilder.Entity<RemovedIngredient>(removed =>
        {
            removed.Property(r => r.NameNlNormalized).HasMaxLength(RecipeRules.IngredientNameMax);
            removed.Property(r => r.NameEnNormalized).HasMaxLength(RecipeRules.IngredientNameMax);
            removed.HasIndex(r => r.OldId).IsUnique();
            // A typed name finds its row by the name, a removal finds the rows that point to the removed replacement.
            removed.HasIndex(r => r.NameNlNormalized);
            removed.HasIndex(r => r.NameEnNormalized);
            removed.HasIndex(r => r.ReplacedById);
            removed.HasOne<Ingredient>().WithMany().HasForeignKey(r => r.ReplacedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<IngredientReplacement>(note =>
        {
            note.Property(n => n.Was).HasMaxLength(RecipeRules.IngredientNameMax);
            note.Property(n => n.Now).HasMaxLength(RecipeRules.IngredientNameMax);
            // The recipe comes first: the recipe page reads the notes of one member on one recipe.
            note.HasIndex(n => new { n.RecipeId, n.UserId });
            note.HasIndex(n => n.UserId);
            note.HasIndex(n => n.ContributionId);
            note.HasOne<Recipe>().WithMany().HasForeignKey(n => n.RecipeId).OnDelete(DeleteBehavior.Cascade);
            note.HasOne<User>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            note.HasOne<Contribution>().WithMany().HasForeignKey(n => n.ContributionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IngredientSwap>(swap =>
        {
            swap.Property(s => s.TipNl).HasMaxLength(SwapRules.TipMax);
            swap.Property(s => s.TipEn).HasMaxLength(SwapRules.TipMax);
            swap.HasIndex(s => new { s.FromIngredientId, s.ToIngredientId }).IsUnique();
            swap.HasIndex(s => new { s.FromIngredientId, s.Position });
            swap.ToTable(table => table.HasCheckConstraint("CK_IngredientSwaps_Pair", "\"FromIngredientId\" <> \"ToIngredientId\""));
            swap.HasOne<Ingredient>().WithMany().HasForeignKey(s => s.FromIngredientId).OnDelete(DeleteBehavior.Restrict);
            swap.HasOne<Ingredient>().WithMany().HasForeignKey(s => s.ToIngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TextTranslation>(translation =>
        {
            translation.Property(t => t.Key).HasMaxLength(40);
            translation.Property(t => t.SourceHash).HasMaxLength(16);
            // A filtered index cannot serve a read of all of a recipe's rows, or the cascade from the recipe.
            translation.HasIndex(t => t.RecipeId);
            // One translation per text: SQLite treats an empty ContributionId as distinct in a unique index, so each owner has its own filtered index.
            translation.HasIndex(t => new { t.RecipeId, t.Key }).IsUnique().HasFilter("\"ContributionId\" IS NULL");
            translation.HasIndex(t => new { t.ContributionId, t.Key }).IsUnique().HasFilter("\"ContributionId\" IS NOT NULL");
            translation.HasOne<Recipe>().WithMany().HasForeignKey(t => t.RecipeId).OnDelete(DeleteBehavior.Cascade);
            translation.HasOne<Contribution>().WithMany().HasForeignKey(t => t.ContributionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Recipe>(recipe =>
        {
            recipe.Property(r => r.Name).HasMaxLength(RecipeRules.NameMax);
            recipe.Property(r => r.NameNormalized).HasMaxLength(RecipeRules.NameMax);
            recipe.Property(r => r.Description).HasMaxLength(RecipeRules.DescriptionMax);
            recipe.Property(r => r.SourceName).HasMaxLength(RecipeRules.SourceNameMax);
            recipe.Property(r => r.SourceBrand).HasMaxLength(RecipeRules.SourceNameMax);
            recipe.Property(r => r.SourceLink).HasMaxLength(RecipeRules.SourceLinkMax);
            recipe.Property(r => r.SourceBarcode).HasMaxLength(ProductTime.BarcodeMax);
            recipe.HasIndex(r => r.SourceBarcode).HasFilter("\"SourceBarcode\" IS NOT NULL");
            // Named here, or the key's index below would take its place: EF keeps no index of its own for a column that starts another one.
            recipe.HasIndex(r => r.AuthorId);
            recipe.HasIndex(r => new { r.AuthorId, r.CreateKey }).IsUnique().HasFilter("\"CreateKey\" IS NOT NULL");
            recipe.Property(r => r.Version).IsConcurrencyToken();
            recipe.Property(r => r.Language).HasMaxLength(RecipeLanguages.CodeMax);
            recipe.HasOne(r => r.Author).WithMany().HasForeignKey(r => r.AuthorId).OnDelete(DeleteBehavior.Restrict);
            recipe.HasMany(r => r.Ingredients).WithOne().HasForeignKey(line => line.RecipeId).OnDelete(DeleteBehavior.Cascade);
            recipe.HasMany(r => r.Steps).WithOne().HasForeignKey(step => step.RecipeId).OnDelete(DeleteBehavior.Cascade);
            recipe.Ignore(r => r.BasedOn);
        });

        modelBuilder.Entity<RecipeOrigin>(origin =>
        {
            origin.HasKey(o => o.RecipeId);
            // A delete of an original stores its name in its copies' rows.
            origin.HasIndex(o => o.OriginalId);
            origin.Property(o => o.Name).HasMaxLength(RecipeRules.NameMax);
            origin.Property(o => o.Language).HasMaxLength(RecipeLanguages.CodeMax);
            // No key to the original or to its author (RecipeOrigin): the line stays when either goes.
            origin.HasOne(o => o.Recipe).WithOne().HasForeignKey<RecipeOrigin>(o => o.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShareLink>(link =>
        {
            link.Property(l => l.Code).HasMaxLength(ShareLink.CodeLength).IsFixedLength();
            link.HasIndex(l => l.Code).IsUnique();
            // The unique index gives a recipe one link at most.
            link.HasIndex(l => l.RecipeId).IsUnique();
            link.HasOne<Recipe>().WithMany().HasForeignKey(l => l.RecipeId).OnDelete(DeleteBehavior.Cascade);
            link.HasOne<User>().WithMany().HasForeignKey(l => l.CreatedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RecipePhoto>(photo =>
        {
            photo.Property(p => p.FileName).HasMaxLength(PhotoLimits.NameLength).IsFixedLength();
            photo.HasIndex(p => p.FileName).IsUnique();
            // The unique index gives a recipe one photo of each kind at most.
            photo.HasIndex(p => new { p.RecipeId, p.Kind }).IsUnique();
            photo.HasOne<Recipe>().WithMany(r => r.Photos).HasForeignKey(p => p.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProductTime>(product =>
        {
            product.Property(p => p.Barcode).HasMaxLength(ProductTime.BarcodeMax);
            product.Property(p => p.Name).HasMaxLength(ProductRules.NameMax);
            // One shared time per barcode.
            product.HasIndex(p => p.Barcode).IsUnique();
        });

        modelBuilder.Entity<RecipeView>(view =>
        {
            // One row per member, recipe and day. The recipe comes first, so the index also serves a recipe's count.
            view.HasIndex(v => new { v.RecipeId, v.UserId, v.Day }).IsUnique();
            view.HasIndex(v => v.UserId);
            view.HasOne<Recipe>().WithMany().HasForeignKey(v => v.RecipeId).OnDelete(DeleteBehavior.Cascade);
            view.HasOne<User>().WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipePin>(pin =>
        {
            // One pin per member and recipe. The recipe comes first, so the index also serves the delete with the recipe.
            pin.HasIndex(p => new { p.RecipeId, p.UserId }).IsUnique();
            pin.HasIndex(p => p.UserId);
            pin.HasOne<Recipe>().WithMany().HasForeignKey(p => p.RecipeId).OnDelete(DeleteBehavior.Cascade);
            pin.HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeAdd>(add =>
        {
            // One add per member and recipe. The recipe comes first, so the index also serves the delete with the recipe.
            add.HasIndex(a => new { a.RecipeId, a.UserId }).IsUnique();
            add.HasIndex(a => a.UserId);
            add.HasOne<Recipe>().WithMany().HasForeignKey(a => a.RecipeId).OnDelete(DeleteBehavior.Cascade);
            add.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeNote>(note =>
        {
            // One note per member and recipe. The recipe comes first, so the index also serves a recipe's read.
            note.HasIndex(n => new { n.RecipeId, n.UserId }).IsUnique();
            note.HasIndex(n => n.UserId);
            note.HasOne<Recipe>().WithMany().HasForeignKey(n => n.RecipeId).OnDelete(DeleteBehavior.Cascade);
            note.HasOne<User>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeRating>(rating =>
        {
            rating.Property(r => r.AuthorVariationName).HasMaxLength(RecipeRules.VariationNameMax);
            // One rating per member and recipe. The recipe comes first, so the index also serves a recipe's average.
            rating.HasIndex(r => new { r.RecipeId, r.UserId }).IsUnique();
            rating.HasIndex(r => r.UserId);
            // Every star is 1 to 5, and the optional ones may be empty.
            rating.ToTable(table => table.HasCheckConstraint(
                "CK_RecipeRatings_Stars",
                "\"WouldMakeAgain\" BETWEEN 1 AND 5" +
                " AND (\"Taste\" IS NULL OR \"Taste\" BETWEEN 1 AND 5)" +
                " AND (\"TimeRight\" IS NULL OR \"TimeRight\" BETWEEN 1 AND 5)" +
                " AND (\"Ease\" IS NULL OR \"Ease\" BETWEEN 1 AND 5)"));
            rating.HasOne<Recipe>().WithMany().HasForeignKey(r => r.RecipeId).OnDelete(DeleteBehavior.Cascade);
            rating.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CookedMeal>(cooked =>
        {
            // One row per member, recipe and day. The recipe comes first, so the index also serves a recipe's read.
            cooked.HasIndex(c => new { c.RecipeId, c.UserId, c.Day }).IsUnique();
            cooked.HasIndex(c => c.UserId);
            // The release before inserts without this column.
            cooked.Property(c => c.SavedCents).HasDefaultValue(0);
            cooked.HasOne<Recipe>().WithMany().HasForeignKey(c => c.RecipeId).OnDelete(DeleteBehavior.Cascade);
            cooked.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeRevision>(revision =>
        {
            // The recipe's revisions are read together, and the delete with the recipe finds them.
            revision.HasIndex(r => r.RecipeId);
            revision.HasOne<Recipe>().WithMany().HasForeignKey(r => r.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ImportJob>(job =>
        {
            // The list of a member's jobs, and the sweep by the day a job finished.
            job.HasIndex(j => j.UserId);
            job.HasIndex(j => j.FinishedAt);
            job.HasOne<User>().WithMany().HasForeignKey(j => j.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Group>(group => group.Property(g => g.Name).HasMaxLength(Group.NameMax));

        modelBuilder.Entity<GroupMember>(member =>
        {
            // One row per group and member. The group comes first, so the index also serves the delete with the group.
            member.HasIndex(m => new { m.GroupId, m.UserId }).IsUnique();
            member.HasIndex(m => m.UserId);
            member.HasOne<Group>().WithMany().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
            member.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GroupFoodRule>(rule =>
        {
            // Like the member's own rules: an ingredient is in at most one rule of a group, and an allergen too.
            rule.HasIndex(r => new { r.GroupId, r.IngredientId }).IsUnique().HasFilter("\"IngredientId\" IS NOT NULL");
            rule.HasIndex(r => new { r.GroupId, r.Allergen }).IsUnique().HasFilter("\"Allergen\" IS NOT NULL");
            // Kind 3 is an allergen rule, 1 an ingredient rule: each row holds exactly what its kind needs.
            rule.ToTable(table => table.HasCheckConstraint(
                "CK_GroupFoodRules_Kind",
                "(\"Kind\" = 3 AND \"Allergen\" IS NOT NULL AND \"IngredientId\" IS NULL) OR (\"Kind\" = 1 AND \"IngredientId\" IS NOT NULL AND \"Allergen\" IS NULL)"));
            rule.HasOne<Group>().WithMany().HasForeignKey(r => r.GroupId).OnDelete(DeleteBehavior.Cascade);
            rule.HasOne<Ingredient>().WithMany().HasForeignKey(r => r.IngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlannedMeal>(meal =>
        {
            // The plan and the day come first: the week page reads one plan over a range of days.
            meal.HasIndex(m => new { m.GroupId, m.Day });
            meal.HasIndex(m => new { m.OwnerId, m.Day });
            // The recipe's index also serves the delete with the recipe, and the sweep reads by day.
            meal.HasIndex(m => m.RecipeId);
            meal.HasIndex(m => m.Day);
            // A meal belongs to a group or to one member, never both and never neither.
            meal.ToTable(table => table.HasCheckConstraint(
                "CK_PlannedMeals_Plan",
                "(\"GroupId\" IS NOT NULL AND \"OwnerId\" IS NULL) OR (\"GroupId\" IS NULL AND \"OwnerId\" IS NOT NULL)"));
            meal.HasOne<Group>().WithMany().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
            meal.HasOne<User>().WithMany().HasForeignKey(m => m.OwnerId).OnDelete(DeleteBehavior.Cascade);
            meal.HasOne<Recipe>().WithMany().HasForeignKey(m => m.RecipeId).OnDelete(DeleteBehavior.Cascade);
            meal.HasMany(m => m.Frozen).WithOne().HasForeignKey(f => f.MealId).OnDelete(DeleteBehavior.Cascade);
            meal.HasMany(m => m.GuestIngredients).WithOne().HasForeignKey(g => g.MealId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlannedMealGuestIngredient>(guest =>
        {
            guest.HasIndex(g => new { g.MealId, g.IngredientId }).IsUnique();
            guest.HasOne<Ingredient>().WithMany().HasForeignKey(g => g.IngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlannedMealFrozen>(frozen =>
        {
            // One row per meal and ingredient. The meal comes first, so the index also serves the delete with the meal.
            frozen.HasIndex(f => new { f.MealId, f.IngredientId }).IsUnique();
            frozen.HasOne<Ingredient>().WithMany().HasForeignKey(f => f.IngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AtHomeRow>(item =>
        {
            // The list comes first: the page reads one list whole.
            item.HasIndex(i => i.GroupId);
            item.HasIndex(i => i.OwnerId);
            // The ingredient's index also serves the move when the admin replaces an ingredient.
            item.HasIndex(i => i.IngredientId);
            item.Property(i => i.Name).HasMaxLength(AtHomeRules.NameMax);
            // A row belongs to a group's list or to one member's own, never both and never neither.
            item.ToTable(table => table.HasCheckConstraint(
                "CK_AtHomeItems_List",
                "(\"GroupId\" IS NOT NULL AND \"OwnerId\" IS NULL) OR (\"GroupId\" IS NULL AND \"OwnerId\" IS NOT NULL)"));
            // A row is a catalogue ingredient or a ready-to-eat item with a typed name, never both and never neither.
            item.ToTable(table => table.HasCheckConstraint(
                "CK_AtHomeItems_Kind",
                "(\"IngredientId\" IS NOT NULL AND \"Name\" IS NULL) OR (\"IngredientId\" IS NULL AND \"Name\" IS NOT NULL)"));
            item.HasOne<Group>().WithMany().HasForeignKey(i => i.GroupId).OnDelete(DeleteBehavior.Cascade);
            item.HasOne<User>().WithMany().HasForeignKey(i => i.OwnerId).OnDelete(DeleteBehavior.Cascade);
            item.HasOne<Ingredient>().WithMany().HasForeignKey(i => i.IngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DayEntryRow>(entry =>
        {
            // As a planned meal: the week page reads one plan over a range of days, and the sweep reads by day.
            entry.HasIndex(e => new { e.GroupId, e.Day });
            entry.HasIndex(e => new { e.OwnerId, e.Day });
            entry.HasIndex(e => e.Day);
            // Ready to eat sums what one At home list has planned.
            entry.HasIndex(e => e.ListGroupId);
            entry.HasIndex(e => e.ListOwnerId);
            entry.Property(e => e.Text).HasMaxLength(DayEntryRules.TextMax);
            entry.ToTable(table => table.HasCheckConstraint(
                "CK_DayEntries_Plan",
                "(\"GroupId\" IS NOT NULL AND \"OwnerId\" IS NULL) OR (\"GroupId\" IS NULL AND \"OwnerId\" IS NOT NULL)"));
            entry.HasOne<Group>().WithMany().HasForeignKey(e => e.GroupId).OnDelete(DeleteBehavior.Cascade);
            entry.HasOne<User>().WithMany().HasForeignKey(e => e.OwnerId).OnDelete(DeleteBehavior.Cascade);
            // The list an item came from can go while the entry stays on another plan.
            entry.HasOne<Group>().WithMany().HasForeignKey(e => e.ListGroupId).OnDelete(DeleteBehavior.SetNull);
            entry.HasOne<User>().WithMany().HasForeignKey(e => e.ListOwnerId).OnDelete(DeleteBehavior.SetNull);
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

        modelBuilder.Entity<Variation>(variation =>
        {
            variation.ToTable("Variations");
            variation.Property(v => v.Name).HasMaxLength(RecipeRules.VariationNameMax);
            variation.HasOne<Recipe>().WithMany(r => r.Variations).HasForeignKey(v => v.RecipeId).OnDelete(DeleteBehavior.Cascade);
            variation.HasMany(v => v.Changes).WithOne().HasForeignKey(change => change.VariationId).OnDelete(DeleteBehavior.Cascade);
            variation.HasMany(v => v.Steps).WithOne().HasForeignKey(step => step.VariationId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VariationChange>(change =>
        {
            change.ToTable("VariationChanges");
            change.Property(c => c.Section).HasMaxLength(RecipeRules.SectionMax);
            change.Property(c => c.Note).HasMaxLength(RecipeRules.NoteMax);
            change.HasOne(c => c.Ingredient).WithMany().HasForeignKey(c => c.IngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<VariationStep>(step =>
        {
            step.ToTable("VariationSteps");
            step.Property(s => s.Text).HasMaxLength(RecipeRules.StepTextMax);
        });

        modelBuilder.Entity<Contribution>(contribution =>
        {
            contribution.ToTable("ContributedVariations");
            contribution.Property(c => c.Name).HasMaxLength(RecipeRules.VariationNameMax);
            contribution.Property(c => c.Language).HasMaxLength(RecipeLanguages.CodeMax);
            contribution.HasOne<Recipe>().WithMany(r => r.Contributions).HasForeignKey(c => c.RecipeId).OnDelete(DeleteBehavior.Cascade);
            contribution.HasOne(c => c.Creator).WithMany().HasForeignKey(c => c.CreatorId).OnDelete(DeleteBehavior.Restrict);
            contribution.HasMany(c => c.Changes).WithOne().HasForeignKey(change => change.ContributionId).OnDelete(DeleteBehavior.Cascade);
            contribution.HasMany(c => c.Steps).WithOne().HasForeignKey(step => step.ContributionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContributionChange>(change =>
        {
            change.ToTable("ContributedVariationChanges");
            change.Property(c => c.Section).HasMaxLength(RecipeRules.SectionMax);
            change.Property(c => c.Note).HasMaxLength(RecipeRules.NoteMax);
            change.HasOne(c => c.Ingredient).WithMany().HasForeignKey(c => c.IngredientId).OnDelete(DeleteBehavior.Restrict);
            change.HasOne(c => c.WasIngredient).WithMany().HasForeignKey(c => c.WasIngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ContributionStep>(step =>
        {
            step.ToTable("ContributedVariationSteps");
            step.Property(s => s.Text).HasMaxLength(RecipeRules.StepTextMax);
            step.Property(s => s.WasText).HasMaxLength(RecipeRules.StepTextMax);
        });
    }
}
