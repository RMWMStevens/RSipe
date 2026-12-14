using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupFoodRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DefaultGroupId",
                table: "Users",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Diet",
                table: "Groups",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GroupFoodRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    IngredientId = table.Column<int>(type: "INTEGER", nullable: true),
                    Allergen = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupFoodRules", x => x.Id);
                    table.CheckConstraint("CK_GroupFoodRules_Kind", "(\"Kind\" = 3 AND \"Allergen\" IS NOT NULL AND \"IngredientId\" IS NULL) OR (\"Kind\" = 1 AND \"IngredientId\" IS NOT NULL AND \"Allergen\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_GroupFoodRules_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GroupFoodRules_Ingredients_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GroupFoodRules_GroupId_Allergen",
                table: "GroupFoodRules",
                columns: new[] { "GroupId", "Allergen" },
                unique: true,
                filter: "\"Allergen\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_GroupFoodRules_GroupId_IngredientId",
                table: "GroupFoodRules",
                columns: new[] { "GroupId", "IngredientId" },
                unique: true,
                filter: "\"IngredientId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_GroupFoodRules_IngredientId",
                table: "GroupFoodRules",
                column: "IngredientId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GroupFoodRules");

            migrationBuilder.DropColumn(
                name: "DefaultGroupId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Diet",
                table: "Groups");
        }
    }
}
