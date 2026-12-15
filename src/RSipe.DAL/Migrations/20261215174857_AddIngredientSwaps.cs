using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddIngredientSwaps : Migration
    {

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IngredientSwaps",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FromIngredientId = table.Column<int>(type: "INTEGER", nullable: false),
                    ToIngredientId = table.Column<int>(type: "INTEGER", nullable: false),
                    Factor = table.Column<decimal>(type: "TEXT", nullable: false),
                    Unit = table.Column<int>(type: "INTEGER", nullable: true),
                    TipNl = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    TipEn = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Position = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IngredientSwaps", x => x.Id);
                    table.CheckConstraint("CK_IngredientSwaps_Pair", "\"FromIngredientId\" <> \"ToIngredientId\"");
                    table.ForeignKey(
                        name: "FK_IngredientSwaps_Ingredients_FromIngredientId",
                        column: x => x.FromIngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IngredientSwaps_Ingredients_ToIngredientId",
                        column: x => x.ToIngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IngredientSwaps_FromIngredientId_Position",
                table: "IngredientSwaps",
                columns: new[] { "FromIngredientId", "Position" });

            migrationBuilder.CreateIndex(
                name: "IX_IngredientSwaps_FromIngredientId_ToIngredientId",
                table: "IngredientSwaps",
                columns: new[] { "FromIngredientId", "ToIngredientId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IngredientSwaps_ToIngredientId",
                table: "IngredientSwaps",
                column: "ToIngredientId");

            SwapSeed.InsertIngredients(migrationBuilder, SwapSeed.PlantIngredients);
            SwapSeed.Insert(migrationBuilder, SwapSeed.First);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IngredientSwaps");
        }
    }
}
