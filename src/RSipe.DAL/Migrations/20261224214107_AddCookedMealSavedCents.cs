using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddCookedMealSavedCents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SavedCents",
                table: "CookedMeals",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SavedCents",
                table: "CookedMeals");
        }
    }
}
