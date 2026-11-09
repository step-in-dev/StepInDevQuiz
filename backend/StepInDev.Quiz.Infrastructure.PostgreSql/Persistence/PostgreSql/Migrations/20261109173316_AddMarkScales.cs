using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class AddMarkScales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MarkScaleId",
                table: "Quizzes",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MarkScales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    NameNormalized = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    BandsJson = table.Column<string>(type: "text", nullable: false),
                    IsDefaultForNewQuizzes = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarkScales", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Quizzes_MarkScaleId",
                table: "Quizzes",
                column: "MarkScaleId");

            migrationBuilder.CreateIndex(
                name: "IX_MarkScales_NameNormalized",
                table: "MarkScales",
                column: "NameNormalized",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Quizzes_MarkScales_MarkScaleId",
                table: "Quizzes",
                column: "MarkScaleId",
                principalTable: "MarkScales",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Starter ten-point scale. Hard-coded so the migration stays frozen.
            migrationBuilder.InsertData(
                table: "MarkScales",
                columns: ["Id", "Name", "NameNormalized", "BandsJson", "IsDefaultForNewQuizzes", "CreatedAt", "UpdatedAt"],
                values:
                [
                    new Guid("a1111111-1111-4111-8111-111111111111"),
                    "Десятибалльная",
                    "ДЕСЯТИБАЛЛЬНАЯ",
                    """[{"fromPercentInclusive":0,"label":"0"},{"fromPercentInclusive":1,"label":"3"},{"fromPercentInclusive":31,"label":"4"},{"fromPercentInclusive":41,"label":"5"},{"fromPercentInclusive":51,"label":"6"},{"fromPercentInclusive":64,"label":"7"},{"fromPercentInclusive":74,"label":"8"},{"fromPercentInclusive":84,"label":"9"},{"fromPercentInclusive":94,"label":"10"}]""",
                    true,
                    new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Quizzes_MarkScales_MarkScaleId",
                table: "Quizzes");

            migrationBuilder.DropTable(
                name: "MarkScales");

            migrationBuilder.DropIndex(
                name: "IX_Quizzes_MarkScaleId",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "MarkScaleId",
                table: "Quizzes");
        }
    }
}
