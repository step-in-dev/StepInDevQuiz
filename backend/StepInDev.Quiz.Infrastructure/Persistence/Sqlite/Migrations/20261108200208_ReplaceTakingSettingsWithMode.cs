using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceTakingSettingsWithMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Mode",
                table: "Quizzes",
                type: "TEXT",
                nullable: false,
                defaultValue: "Control");

            migrationBuilder.Sql(
                """
                UPDATE "Quizzes"
                SET "TimeLimitMinutes" = CASE
                    WHEN "OverrideTakingSettings" = 1 AND "TimeLimitMinutes" IS NOT NULL THEN "TimeLimitMinutes"
                    ELSE 10
                END;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "TimeLimitMinutes",
                table: "Quizzes",
                type: "INTEGER",
                nullable: false,
                defaultValue: 10,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "CollectStudentInfo",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "OverrideTakingSettings",
                table: "Quizzes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CollectStudentInfo",
                table: "Quizzes",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "OverrideTakingSettings",
                table: "Quizzes",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<int>(
                name: "TimeLimitMinutes",
                table: "Quizzes",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.DropColumn(
                name: "Mode",
                table: "Quizzes");
        }
    }
}
