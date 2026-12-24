using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddAtHomeItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AtHomeItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GroupId = table.Column<int>(type: "INTEGER", nullable: true),
                    OwnerId = table.Column<int>(type: "INTEGER", nullable: true),
                    IngredientId = table.Column<int>(type: "INTEGER", nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Count = table.Column<int>(type: "INTEGER", nullable: false),
                    PackAmount = table.Column<int>(type: "INTEGER", nullable: true),
                    PackUnit = table.Column<int>(type: "INTEGER", nullable: true),
                    InFreezer = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AtHomeItems", x => x.Id);
                    table.CheckConstraint("CK_AtHomeItems_Kind", "(\"IngredientId\" IS NOT NULL AND \"Name\" IS NULL) OR (\"IngredientId\" IS NULL AND \"Name\" IS NOT NULL)");
                    table.CheckConstraint("CK_AtHomeItems_Plan", "(\"GroupId\" IS NOT NULL AND \"OwnerId\" IS NULL) OR (\"GroupId\" IS NULL AND \"OwnerId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_AtHomeItems_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AtHomeItems_Ingredients_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AtHomeItems_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AtHomeItems_GroupId",
                table: "AtHomeItems",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_AtHomeItems_IngredientId",
                table: "AtHomeItems",
                column: "IngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_AtHomeItems_OwnerId",
                table: "AtHomeItems",
                column: "OwnerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AtHomeItems");
        }
    }
}
