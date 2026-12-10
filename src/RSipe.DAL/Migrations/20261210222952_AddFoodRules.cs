using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddFoodRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Diet",
                table: "Users",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FoodRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    IngredientId = table.Column<int>(type: "INTEGER", nullable: true),
                    Allergen = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FoodRules", x => x.Id);
                    table.CheckConstraint("CK_FoodRules_Kind", "(\"Kind\" = 3 AND \"Allergen\" IS NOT NULL AND \"IngredientId\" IS NULL) OR (\"Kind\" IN (1, 2) AND \"IngredientId\" IS NOT NULL AND \"Allergen\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_FoodRules_Ingredients_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FoodRules_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FoodRules_IngredientId",
                table: "FoodRules",
                column: "IngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_FoodRules_UserId_Allergen",
                table: "FoodRules",
                columns: new[] { "UserId", "Allergen" },
                unique: true,
                filter: "\"Allergen\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FoodRules_UserId_IngredientId",
                table: "FoodRules",
                columns: new[] { "UserId", "IngredientId" },
                unique: true,
                filter: "\"IngredientId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FoodRules");

            migrationBuilder.DropColumn(
                name: "Diet",
                table: "Users");
        }
    }
}
