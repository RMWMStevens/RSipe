using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddIngredientAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EditedByAdminAt",
                table: "Ingredients",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "IngredientReplacements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RecipeId = table.Column<int>(type: "INTEGER", nullable: false),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false),
                    ContributionId = table.Column<int>(type: "INTEGER", nullable: true),
                    Was = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Now = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IngredientReplacements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IngredientReplacements_ContributedVariations_ContributionId",
                        column: x => x.ContributionId,
                        principalTable: "ContributedVariations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IngredientReplacements_Recipes_RecipeId",
                        column: x => x.RecipeId,
                        principalTable: "Recipes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IngredientReplacements_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RemovedIngredients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OldId = table.Column<int>(type: "INTEGER", nullable: false),
                    NameNlNormalized = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    NameEnNormalized = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    ReplacedById = table.Column<int>(type: "INTEGER", nullable: true),
                    RemovedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RemovedIngredients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RemovedIngredients_Ingredients_ReplacedById",
                        column: x => x.ReplacedById,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IngredientReplacements_ContributionId",
                table: "IngredientReplacements",
                column: "ContributionId");

            migrationBuilder.CreateIndex(
                name: "IX_IngredientReplacements_RecipeId_UserId",
                table: "IngredientReplacements",
                columns: new[] { "RecipeId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_IngredientReplacements_UserId",
                table: "IngredientReplacements",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_RemovedIngredients_NameEnNormalized",
                table: "RemovedIngredients",
                column: "NameEnNormalized");

            migrationBuilder.CreateIndex(
                name: "IX_RemovedIngredients_NameNlNormalized",
                table: "RemovedIngredients",
                column: "NameNlNormalized");

            migrationBuilder.CreateIndex(
                name: "IX_RemovedIngredients_OldId",
                table: "RemovedIngredients",
                column: "OldId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RemovedIngredients_ReplacedById",
                table: "RemovedIngredients",
                column: "ReplacedById");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IngredientReplacements");

            migrationBuilder.DropTable(
                name: "RemovedIngredients");

            migrationBuilder.DropColumn(
                name: "EditedByAdminAt",
                table: "Ingredients");
        }
    }
}
