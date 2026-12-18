using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddNutrition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "GramsPerPiece",
                table: "Ingredients",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NevoCode",
                table: "Ingredients",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NevoFoods",
                columns: table => new
                {
                    Code = table.Column<int>(type: "INTEGER", nullable: false),
                    NameNl = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    NameEn = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Kcal = table.Column<decimal>(type: "TEXT", nullable: false),
                    Protein = table.Column<decimal>(type: "TEXT", nullable: false),
                    Carbohydrate = table.Column<decimal>(type: "TEXT", nullable: false),
                    Fat = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NevoFoods", x => x.Code);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ingredients_NevoCode",
                table: "Ingredients",
                column: "NevoCode");

            migrationBuilder.AddForeignKey(
                name: "FK_Ingredients_NevoFoods_NevoCode",
                table: "Ingredients",
                column: "NevoCode",
                principalTable: "NevoFoods",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);

            NevoFoodSeed.Insert(migrationBuilder, NevoFoodSeed.First);
            NevoLinkSeed.Apply(migrationBuilder, NevoLinkSeed.First);
            GramsPerPieceSeed.Apply(migrationBuilder, GramsPerPieceSeed.First);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Ingredients_NevoFoods_NevoCode",
                table: "Ingredients");

            migrationBuilder.DropTable(
                name: "NevoFoods");

            migrationBuilder.DropIndex(
                name: "IX_Ingredients_NevoCode",
                table: "Ingredients");

            migrationBuilder.DropColumn(
                name: "GramsPerPiece",
                table: "Ingredients");

            migrationBuilder.DropColumn(
                name: "NevoCode",
                table: "Ingredients");
        }
    }
}
