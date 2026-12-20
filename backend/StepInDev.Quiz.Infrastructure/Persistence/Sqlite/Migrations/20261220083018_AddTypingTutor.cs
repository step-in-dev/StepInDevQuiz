using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddTypingTutor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TypingCatalogConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    EnableRu = table.Column<bool>(type: "INTEGER", nullable: false),
                    EnableEn = table.Column<bool>(type: "INTEGER", nullable: false),
                    EnableBe = table.Column<bool>(type: "INTEGER", nullable: false),
                    ShowBuiltIn = table.Column<bool>(type: "INTEGER", nullable: false),
                    ShowCustom = table.Column<bool>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TypingCatalogConfigs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TypingFolders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TypingFolders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TypingTexts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Language = table.Column<int>(type: "INTEGER", nullable: false),
                    Body = table.Column<string>(type: "TEXT", nullable: false),
                    FolderId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TypingTexts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TypingTexts_TypingFolders_FolderId",
                        column: x => x.FolderId,
                        principalTable: "TypingFolders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TypingCatalogConfigs_Code",
                table: "TypingCatalogConfigs",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TypingFolders_Name",
                table: "TypingFolders",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TypingTexts_Code",
                table: "TypingTexts",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TypingTexts_FolderId",
                table: "TypingTexts",
                column: "FolderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TypingCatalogConfigs");

            migrationBuilder.DropTable(
                name: "TypingTexts");

            migrationBuilder.DropTable(
                name: "TypingFolders");
        }
    }
}
