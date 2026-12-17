using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddPlantPackSizes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            PackSizeSeed.Apply(migrationBuilder, PackSizeSeed.PlantIngredients);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
