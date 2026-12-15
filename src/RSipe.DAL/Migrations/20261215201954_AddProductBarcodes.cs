using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddProductBarcodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SourceBarcode",
                table: "Recipes",
                type: "TEXT",
                maxLength: 13,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "FromOpenFoodFacts",
                table: "RecipePhotos",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ProductTimes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Barcode = table.Column<string>(type: "TEXT", maxLength: 13, nullable: false),
                    CookingMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductTimes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Recipes_SourceBarcode",
                table: "Recipes",
                column: "SourceBarcode",
                filter: "\"SourceBarcode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProductTimes_Barcode",
                table: "ProductTimes",
                column: "Barcode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductTimes");

            migrationBuilder.DropIndex(
                name: "IX_Recipes_SourceBarcode",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "SourceBarcode",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "FromOpenFoodFacts",
                table: "RecipePhotos");
        }
    }
}
