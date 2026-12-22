using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddDutchIngredients : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Data only. The stamps come first: they find a typed row that a new row takes over while it is still unverified.
            RecipeStamps.Raise(migrationBuilder, ChangedRows());

            // The new ingredients before the rest, because the other files find them by name.
            SwapSeed.InsertIngredients(migrationBuilder, IngredientSeed.Dutch, leaveAdminWork: true);
            NevoLinkSeed.Apply(migrationBuilder, NevoLinkSeed.Dutch);
            GramsPerPieceSeed.Apply(migrationBuilder, GramsPerPieceSeed.Dutch);
            GramsPerCupSeed.Apply(migrationBuilder, GramsPerCupSeed.Dutch);
            PackSizeSeed.Apply(migrationBuilder, PackSizeSeed.Dutch);
            ShortNamesSeed.Apply(migrationBuilder, ShortNamesSeed.Dutch);
            LabelChangeSeed.Apply(migrationBuilder, LabelChangeSeed.Dutch);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }

        // The rows whose labels or weights change, which recipes show: the label changes and the weights of older rows (the
        // admin's work stays as it is), and typed rows that a new row takes over.
        private static string ChangedRows()
        {
            var changed = LabelChangeSeed.Read(LabelChangeSeed.Dutch).Select(row => row.NameEnNormalized)
                .Concat(GramsPerPieceSeed.Read(GramsPerPieceSeed.Dutch).Select(row => row.NameEnNormalized));
            var cups = GramsPerCupSeed.Read(GramsPerCupSeed.Dutch).Select(row => row.NameEnNormalized);
            var added = IngredientSeed.Read(IngredientSeed.Dutch);
            return $"(\"NameEnNormalized\" IN ({Names(changed)}) AND \"EditedByAdminAt\" IS NULL) "
                + $"OR \"NameEnNormalized\" IN ({Names(cups)}) "
                + "OR (\"LabelsVerified\" = 0 AND \"EditedByAdminAt\" IS NULL AND "
                + $"(\"NameNlNormalized\" IN ({Names(added.Select(row => row.NameNlNormalized))}) OR \"NameEnNormalized\" IN ({Names(added.Select(row => row.NameEnNormalized))})))";
        }

        private static string Names(IEnumerable<string> names) =>
            string.Join(", ", names.Distinct(StringComparer.Ordinal).Select(name => $"'{name.Replace("'", "''", StringComparison.Ordinal)}'"));
    }
}
