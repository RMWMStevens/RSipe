using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class UseUsdaValues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Data only. A cup weight or days-fresh value stays only when it is RSipe's own or the Dutch file's: every
            // other one goes, whatever English name the ingredient has, and USDA's come. What USDA lacks stays empty.
            var oldCups = OldValues("GramsPerCup", GramsPerCupSeed.Read(GramsPerCupSeed.Dutch).Select(row => row.NameEnNormalized));
            var oldDays = OldValues("DaysFresh", DaysFreshSeed.Read(DaysFreshSeed.First).Select(row => row.NameEnNormalized));
            var gained = Names(GramsPerCupSeed.Read(GramsPerCupSeed.Usda).Select(row => row.NameEnNormalized)
                .Concat(DaysFreshSeed.Read(DaysFreshSeed.Usda).Select(row => row.NameEnNormalized)));

            // The stamps come first, for the offline copies of the recipes that show these values.
            RecipeStamps.Raise(migrationBuilder, $"\"NameEnNormalized\" IN ({gained}) OR {oldCups} OR {oldDays}");

            migrationBuilder.Sql($"UPDATE \"Ingredients\" SET \"GramsPerCup\" = NULL WHERE {oldCups};");
            migrationBuilder.Sql($"UPDATE \"Ingredients\" SET \"DaysFresh\" = NULL WHERE {oldDays};");
            GramsPerCupSeed.Apply(migrationBuilder, GramsPerCupSeed.Usda);
            DaysFreshSeed.Apply(migrationBuilder, DaysFreshSeed.Usda);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }

        private static string OldValues(string column, IEnumerable<string> keep) =>
            $"(\"{column}\" IS NOT NULL AND COALESCE(\"NameEnNormalized\", '') NOT IN ({Names(keep)}))";

        private static string Names(IEnumerable<string> names) =>
            string.Join(", ", names.Select(name => $"'{name.Replace("'", "''", StringComparison.Ordinal)}'"));
    }
}
