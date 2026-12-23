using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreChains : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StoreChains",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StoreChains",
                table: "Users");
        }
    }
}
