using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.DAL.Seed;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class FixNevoLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            NevoLinkSeed.Apply(migrationBuilder, NevoLinkSeed.Fixes);
            GramsPerPieceSeed.Apply(migrationBuilder, GramsPerPieceSeed.Fixes);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
