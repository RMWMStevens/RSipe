using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddDaysFresh : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            DaysFreshSeed.Apply(migrationBuilder, DaysFreshSeed.First);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
