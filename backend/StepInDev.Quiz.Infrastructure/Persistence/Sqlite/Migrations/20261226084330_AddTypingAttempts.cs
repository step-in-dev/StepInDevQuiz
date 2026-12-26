using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddTypingAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowHints",
                table: "TypingTexts",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Mode",
                table: "TypingTexts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "TypingRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TypingTextId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false, defaultValue: ""),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TypingRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TypingRuns_TypingTexts_TypingTextId",
                        column: x => x.TypingTextId,
                        principalTable: "TypingTexts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TypingAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TypingTextId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RunId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FullName = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    OpenedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    ProgressUpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    TypedChars = table.Column<int>(type: "INTEGER", nullable: true),
                    TotalChars = table.Column<int>(type: "INTEGER", nullable: true),
                    ElapsedMs = table.Column<int>(type: "INTEGER", nullable: true),
                    TotalKeystrokes = table.Column<int>(type: "INTEGER", nullable: true),
                    CorrectKeystrokes = table.Column<int>(type: "INTEGER", nullable: true),
                    ErrorCount = table.Column<int>(type: "INTEGER", nullable: true),
                    Cpm = table.Column<int>(type: "INTEGER", nullable: true),
                    Accuracy = table.Column<double>(type: "REAL", nullable: true),
                    WeakChars = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    ClientIpAddress = table.Column<string>(type: "TEXT", maxLength: 45, nullable: true),
                    ClientHostName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TypingAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TypingAttempts_TypingRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "TypingRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TypingAttempts_TypingTexts_TypingTextId",
                        column: x => x.TypingTextId,
                        principalTable: "TypingTexts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TypingAttempts_RunId",
                table: "TypingAttempts",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_TypingAttempts_TypingTextId",
                table: "TypingAttempts",
                column: "TypingTextId");

            migrationBuilder.CreateIndex(
                name: "IX_TypingAttempts_TypingTextId_OpenedAt",
                table: "TypingAttempts",
                columns: new[] { "TypingTextId", "OpenedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TypingAttempts_TypingTextId_RunId",
                table: "TypingAttempts",
                columns: new[] { "TypingTextId", "RunId" });

            migrationBuilder.CreateIndex(
                name: "IX_TypingRuns_TypingTextId_Active",
                table: "TypingRuns",
                column: "TypingTextId",
                unique: true,
                filter: "\"IsActive\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_TypingRuns_TypingTextId_CreatedAt",
                table: "TypingRuns",
                columns: new[] { "TypingTextId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TypingAttempts");

            migrationBuilder.DropTable(
                name: "TypingRuns");

            migrationBuilder.DropColumn(
                name: "AllowHints",
                table: "TypingTexts");

            migrationBuilder.DropColumn(
                name: "Mode",
                table: "TypingTexts");
        }
    }
}
