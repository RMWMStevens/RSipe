using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddRecipeTranslations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Language",
                table: "Recipes",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TranslatedVersion",
                table: "Recipes",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TranslationTriedAt",
                table: "Recipes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "MachineName",
                table: "Ingredients",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Language",
                table: "ContributedVariations",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TranslatedFor",
                table: "ContributedVariations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TranslationTriedAt",
                table: "ContributedVariations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TextTranslations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RecipeId = table.Column<int>(type: "INTEGER", nullable: false),
                    ContributionId = table.Column<int>(type: "INTEGER", nullable: true),
                    Key = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    SourceHash = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Text = table.Column<string>(type: "TEXT", nullable: false),
                    TextNormalized = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TextTranslations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TextTranslations_ContributedVariations_ContributionId",
                        column: x => x.ContributionId,
                        principalTable: "ContributedVariations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TextTranslations_Recipes_RecipeId",
                        column: x => x.RecipeId,
                        principalTable: "Recipes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TextTranslations_ContributionId_Key",
                table: "TextTranslations",
                columns: new[] { "ContributionId", "Key" },
                unique: true,
                filter: "\"ContributionId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TextTranslations_RecipeId_Key",
                table: "TextTranslations",
                columns: new[] { "RecipeId", "Key" },
                unique: true,
                filter: "\"ContributionId\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TextTranslations");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "TranslatedVersion",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "TranslationTriedAt",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "MachineName",
                table: "Ingredients");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "ContributedVariations");

            migrationBuilder.DropColumn(
                name: "TranslatedFor",
                table: "ContributedVariations");

            migrationBuilder.DropColumn(
                name: "TranslationTriedAt",
                table: "ContributedVariations");
        }
    }
}
