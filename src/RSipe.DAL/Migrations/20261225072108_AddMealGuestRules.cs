using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddMealGuestRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GuestAllergens",
                table: "PlannedMeals",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GuestDiet",
                table: "PlannedMeals",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PlannedMealGuestIngredients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MealId = table.Column<int>(type: "INTEGER", nullable: false),
                    IngredientId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlannedMealGuestIngredients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlannedMealGuestIngredients_Ingredients_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlannedMealGuestIngredients_PlannedMeals_MealId",
                        column: x => x.MealId,
                        principalTable: "PlannedMeals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMealGuestIngredients_IngredientId",
                table: "PlannedMealGuestIngredients",
                column: "IngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMealGuestIngredients_MealId_IngredientId",
                table: "PlannedMealGuestIngredients",
                columns: new[] { "MealId", "IngredientId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlannedMealGuestIngredients");

            migrationBuilder.DropColumn(
                name: "GuestAllergens",
                table: "PlannedMeals");

            migrationBuilder.DropColumn(
                name: "GuestDiet",
                table: "PlannedMeals");
        }
    }
}
