using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddContributedVariations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContributedVariations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RecipeId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatorId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Code = table.Column<int>(type: "INTEGER", nullable: false),
                    NeedsUpdateSince = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContributedVariations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContributedVariations_Recipes_RecipeId",
                        column: x => x.RecipeId,
                        principalTable: "Recipes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ContributedVariations_Users_CreatorId",
                        column: x => x.CreatorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContributedVariationChanges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ContributionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    FromLine = table.Column<int>(type: "INTEGER", nullable: true),
                    WasIngredientId = table.Column<int>(type: "INTEGER", nullable: true),
                    WasAmount = table.Column<decimal>(type: "TEXT", nullable: true),
                    WasUnit = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: true),
                    Unit = table.Column<int>(type: "INTEGER", nullable: false),
                    IngredientId = table.Column<int>(type: "INTEGER", nullable: true),
                    Section = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    DontScale = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContributedVariationChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContributedVariationChanges_ContributedVariations_ContributionId",
                        column: x => x.ContributionId,
                        principalTable: "ContributedVariations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ContributedVariationChanges_Ingredients_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContributedVariationChanges_Ingredients_WasIngredientId",
                        column: x => x.WasIngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContributedVariationSteps",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ContributionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Text = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    DurationMinutes = table.Column<int>(type: "INTEGER", nullable: true),
                    IsPrep = table.Column<bool>(type: "INTEGER", nullable: false),
                    ReplacesStep = table.Column<int>(type: "INTEGER", nullable: true),
                    AfterStep = table.Column<int>(type: "INTEGER", nullable: true),
                    WasText = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContributedVariationSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContributedVariationSteps_ContributedVariations_ContributionId",
                        column: x => x.ContributionId,
                        principalTable: "ContributedVariations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContributedVariationChanges_ContributionId",
                table: "ContributedVariationChanges",
                column: "ContributionId");

            migrationBuilder.CreateIndex(
                name: "IX_ContributedVariationChanges_IngredientId",
                table: "ContributedVariationChanges",
                column: "IngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_ContributedVariationChanges_WasIngredientId",
                table: "ContributedVariationChanges",
                column: "WasIngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_ContributedVariations_CreatorId",
                table: "ContributedVariations",
                column: "CreatorId");

            migrationBuilder.CreateIndex(
                name: "IX_ContributedVariations_RecipeId",
                table: "ContributedVariations",
                column: "RecipeId");

            migrationBuilder.CreateIndex(
                name: "IX_ContributedVariationSteps_ContributionId",
                table: "ContributedVariationSteps",
                column: "ContributionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContributedVariationChanges");

            migrationBuilder.DropTable(
                name: "ContributedVariationSteps");

            migrationBuilder.DropTable(
                name: "ContributedVariations");
        }
    }
}
