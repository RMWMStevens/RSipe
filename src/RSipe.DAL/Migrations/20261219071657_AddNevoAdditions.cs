using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddNevoAdditions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Data only: the new ingredients first, because their links and weights find them by name.
            SwapSeed.InsertIngredients(migrationBuilder, IngredientSeed.NevoAdditions, leaveAdminWork: true);
            NevoLinkSeed.Apply(migrationBuilder, NevoLinkSeed.Additions);
            GramsPerPieceSeed.Apply(migrationBuilder, GramsPerPieceSeed.Additions);
            NevoLinkSeed.Apply(migrationBuilder, NevoLinkSeed.MinceFix);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
