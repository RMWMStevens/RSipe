using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class UseUsdaValues : Migration
    {
        // Ingredients whose cup weight USDA FoodData Central lacks: their old weight goes, and none is guessed.
        private static readonly string[] NoUsdaCupWeight =
            ["desiccated coconut", "marzipan", "white spelt flour", "potato starch", "mascarpone"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Data only. The stamps come first, for the offline copies of the recipes that show these weights.
            var changed = GramsPerCupSeed.Read(GramsPerCupSeed.Usda).Select(row => row.NameEnNormalized).Concat(NoUsdaCupWeight);
            RecipeStamps.Raise(migrationBuilder, $"\"NameEnNormalized\" IN ({Names(changed)})");

            migrationBuilder.Sql($"UPDATE \"Ingredients\" SET \"GramsPerCup\" = NULL WHERE \"NameEnNormalized\" IN ({Names(NoUsdaCupWeight)});");
            GramsPerCupSeed.Apply(migrationBuilder, GramsPerCupSeed.Usda);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }

        private static string Names(IEnumerable<string> names) =>
            string.Join(", ", names.Select(name => $"'{name}'"));
    }
}
