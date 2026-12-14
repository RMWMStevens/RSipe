using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupConsent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ShareFoodRules",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AcceptedAt",
                table: "GroupMembers",
                type: "TEXT",
                nullable: true);

            // Groups from before the invite: the earliest member of each (the creator, unless they left) stays in, and
            // everyone added later is invited. Privacy first: nobody's rules count in a group they never accepted.
            migrationBuilder.Sql("""
                UPDATE "GroupMembers" SET "AcceptedAt" = "AddedAt"
                WHERE "Id" = (
                    SELECT first."Id" FROM "GroupMembers" AS first
                    WHERE first."GroupId" = "GroupMembers"."GroupId"
                    ORDER BY first."AddedAt", first."Id" LIMIT 1);
                """);

            // A default group the member has not accepted is no default group any more.
            migrationBuilder.Sql("""
                UPDATE "Users" SET "DefaultGroupId" = NULL
                WHERE "DefaultGroupId" IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM "GroupMembers" AS member
                    WHERE member."GroupId" = "Users"."DefaultGroupId" AND member."UserId" = "Users"."Id" AND member."AcceptedAt" IS NOT NULL);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShareFoodRules",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "AcceptedAt",
                table: "GroupMembers");
        }
    }
}
