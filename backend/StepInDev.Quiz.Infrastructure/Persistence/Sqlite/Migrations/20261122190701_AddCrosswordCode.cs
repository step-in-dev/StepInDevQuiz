using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddCrosswordCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Crosswords",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                """
                UPDATE Crosswords SET Code = replace(replace(upper(substr(hex(randomblob(3)), 1, 6)), '0', 'G'), '1', 'H') WHERE Code = '';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Crosswords_Code",
                table: "Crosswords",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Crosswords_Code",
                table: "Crosswords");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Crosswords");
        }
    }
}
