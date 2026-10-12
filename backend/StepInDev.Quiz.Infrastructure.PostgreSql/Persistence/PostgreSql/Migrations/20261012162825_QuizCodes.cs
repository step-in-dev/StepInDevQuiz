using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class QuizCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Quizzes",
                type: "text",
                nullable: true);

            // Distinct codes from each quiz Id (hex without dashes; map 0/1 away from ambiguous glyphs).
            migrationBuilder.Sql(
                """
                UPDATE "Quizzes"
                SET "Code" = upper(substr(
                    replace(replace(replace(replace("Id"::text, '-', ''), '0', '2'), '1', '3'), 'l', '4'),
                    1, 6));
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "Quizzes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quizzes_Code",
                table: "Quizzes",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Quizzes_Code",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Quizzes");
        }
    }
}
