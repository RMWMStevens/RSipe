using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddSpiceLimit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SpiceMax",
                table: "Users",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SpiceMax",
                table: "Groups",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SpiceMax",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SpiceMax",
                table: "Groups");
        }
    }
}
