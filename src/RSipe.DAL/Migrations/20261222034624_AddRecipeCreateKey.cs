using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddRecipeCreateKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreateKey",
                table: "Recipes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Recipes_AuthorId_CreateKey",
                table: "Recipes",
                columns: new[] { "AuthorId", "CreateKey" },
                unique: true,
                filter: "\"CreateKey\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Recipes_AuthorId_CreateKey",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "CreateKey",
                table: "Recipes");
        }
    }
}
