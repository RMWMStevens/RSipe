using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddDayEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DayEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GroupId = table.Column<int>(type: "INTEGER", nullable: true),
                    OwnerId = table.Column<int>(type: "INTEGER", nullable: true),
                    Day = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Text = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Count = table.Column<int>(type: "INTEGER", nullable: true),
                    ListGroupId = table.Column<int>(type: "INTEGER", nullable: true),
                    ListOwnerId = table.Column<int>(type: "INTEGER", nullable: true),
                    Taken = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DayEntries", x => x.Id);
                    table.CheckConstraint("CK_DayEntries_Plan", "(\"GroupId\" IS NOT NULL AND \"OwnerId\" IS NULL) OR (\"GroupId\" IS NULL AND \"OwnerId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_DayEntries_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DayEntries_Groups_ListGroupId",
                        column: x => x.ListGroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_DayEntries_Users_ListOwnerId",
                        column: x => x.ListOwnerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_DayEntries_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DayEntries_Day",
                table: "DayEntries",
                column: "Day");

            migrationBuilder.CreateIndex(
                name: "IX_DayEntries_GroupId_Day",
                table: "DayEntries",
                columns: new[] { "GroupId", "Day" });

            migrationBuilder.CreateIndex(
                name: "IX_DayEntries_ListGroupId",
                table: "DayEntries",
                column: "ListGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_DayEntries_ListOwnerId",
                table: "DayEntries",
                column: "ListOwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_DayEntries_OwnerId_Day",
                table: "DayEntries",
                columns: new[] { "OwnerId", "Day" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DayEntries");
        }
    }
}
