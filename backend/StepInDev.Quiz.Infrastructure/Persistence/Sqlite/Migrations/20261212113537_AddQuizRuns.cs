using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddQuizRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RunId",
                table: "QuizAttempts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QuizRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuizId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false, defaultValue: ""),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuizRuns_Quizzes_QuizId",
                        column: x => x.QuizId,
                        principalTable: "Quizzes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Backfill: one implicit active run per quiz that already has attempts.
            // Each hex segment uses a fresh randomblob; the concatenated value is a
            // unique uppercase hyphenated GUID in EF Core's SQLite TEXT format.
            migrationBuilder.Sql(
                """
                INSERT INTO "QuizRuns" ("Id", "QuizId", "Name", "CreatedAt", "IsActive")
                SELECT
                    upper(
                        substr(hex(randomblob(16)), 1, 8) || '-' ||
                        substr(hex(randomblob(16)), 9, 4) || '-' ||
                        substr(hex(randomblob(16)), 13, 4) || '-' ||
                        substr(hex(randomblob(16)), 17, 4) || '-' ||
                        substr(hex(randomblob(16)), 21, 12)),
                    "QuizId",
                    '',
                    MIN("OpenedAt"),
                    1
                FROM "QuizAttempts"
                GROUP BY "QuizId";
                """);

            migrationBuilder.Sql(
                """
                UPDATE "QuizAttempts"
                SET "RunId" = (
                    SELECT "Id" FROM "QuizRuns"
                    WHERE "QuizRuns"."QuizId" = "QuizAttempts"."QuizId")
                WHERE "RunId" IS NULL;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "RunId",
                table: "QuizAttempts",
                type: "TEXT",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuizAttempts_QuizId_RunId",
                table: "QuizAttempts",
                columns: new[] { "QuizId", "RunId" });

            migrationBuilder.CreateIndex(
                name: "IX_QuizAttempts_RunId",
                table: "QuizAttempts",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizRuns_QuizId_Active",
                table: "QuizRuns",
                column: "QuizId",
                unique: true,
                filter: "\"IsActive\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_QuizRuns_QuizId_CreatedAt",
                table: "QuizRuns",
                columns: new[] { "QuizId", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_QuizAttempts_QuizRuns_RunId",
                table: "QuizAttempts",
                column: "RunId",
                principalTable: "QuizRuns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QuizAttempts_QuizRuns_RunId",
                table: "QuizAttempts");

            migrationBuilder.DropTable(
                name: "QuizRuns");

            migrationBuilder.DropIndex(
                name: "IX_QuizAttempts_QuizId_RunId",
                table: "QuizAttempts");

            migrationBuilder.DropIndex(
                name: "IX_QuizAttempts_RunId",
                table: "QuizAttempts");

            migrationBuilder.DropColumn(
                name: "RunId",
                table: "QuizAttempts");
        }
    }
}
