using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddPackSizes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PackAmount",
                table: "Ingredients",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PackUnit",
                table: "Ingredients",
                type: "INTEGER",
                nullable: true);

            PackSizeSeed.Apply(migrationBuilder, PackSizeSeed.First);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PackAmount",
                table: "Ingredients");

            migrationBuilder.DropColumn(
                name: "PackUnit",
                table: "Ingredients");
        }
    }
}
