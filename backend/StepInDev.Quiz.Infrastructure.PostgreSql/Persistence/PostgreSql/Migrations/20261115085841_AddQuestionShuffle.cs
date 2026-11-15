using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestionShuffle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "QuestionShuffle",
                table: "Quizzes",
                type: "text",
                nullable: false,
                defaultValue: "All");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "QuestionShuffle",
                table: "Quizzes");
        }
    }
}
