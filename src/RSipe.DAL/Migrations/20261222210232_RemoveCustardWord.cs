using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RSipe.DAL.Migrations
{
    /// <inheritdoc />
    public partial class RemoveCustardWord : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Data only. "custard" is a milk sauce, so it is not a word for custard powder, which is vegan. Only that exact
            // value is cleared. No route lets the admin edit short words, so an edited row is changed too.
            migrationBuilder.Sql("UPDATE \"Ingredients\" SET \"ShortNames\" = NULL WHERE \"NameEnNormalized\" = 'custard powder' AND \"ShortNames\" = 'custard';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
