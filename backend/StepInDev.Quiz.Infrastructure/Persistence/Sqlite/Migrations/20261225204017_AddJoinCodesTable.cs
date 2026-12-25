using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddJoinCodesTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "JoinCodes",
                columns: table => new
                {
                    EntityType = table.Column<string>(type: "TEXT", nullable: false),
                    EntityId = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JoinCodes", x => new { x.EntityType, x.EntityId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_JoinCodes_Code",
                table: "JoinCodes",
                column: "Code",
                unique: true);

            for (var attempt = 0; attempt < 8; attempt++)
            {
                migrationBuilder.Sql(
                    """
                    UPDATE "TypingTexts"
                    SET "Code" = replace(replace(upper(substr(hex(randomblob(3)), 1, 6)), '0', 'G'), '1', 'H')
                    WHERE "Code" IN (SELECT "Code" FROM "Quizzes")
                       OR "Code" IN (SELECT "Code" FROM "Crosswords");
                    """);

                migrationBuilder.Sql(
                    """
                    UPDATE "TypingCatalogConfigs"
                    SET "Code" = replace(replace(upper(substr(hex(randomblob(3)), 1, 6)), '0', 'G'), '1', 'H')
                    WHERE "Code" IN (SELECT "Code" FROM "Quizzes")
                       OR "Code" IN (SELECT "Code" FROM "Crosswords")
                       OR "Code" IN (SELECT "Code" FROM "TypingTexts");
                    """);
            }

            migrationBuilder.Sql(
                """
                INSERT INTO "JoinCodes" ("EntityType", "EntityId", "Code")
                SELECT 'Quiz', UPPER("Id"), "Code" FROM "Quizzes";

                INSERT INTO "JoinCodes" ("EntityType", "EntityId", "Code")
                SELECT 'Crossword', UPPER("Id"), "Code" FROM "Crosswords";

                INSERT INTO "JoinCodes" ("EntityType", "EntityId", "Code")
                SELECT 'TypingText', UPPER("Id"), "Code" FROM "TypingTexts";

                INSERT INTO "JoinCodes" ("EntityType", "EntityId", "Code")
                SELECT 'TypingCatalog', CAST("Id" AS TEXT), "Code" FROM "TypingCatalogConfigs";
                """);

            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS TR_Quizzes_Update_CodeNotInCrosswords;
                DROP TRIGGER IF EXISTS TR_Quizzes_Insert_CodeNotInCrosswords;
                DROP TRIGGER IF EXISTS TR_Crosswords_Update_CodeNotInQuizzes;
                DROP TRIGGER IF EXISTS TR_Crosswords_Insert_CodeNotInQuizzes;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JoinCodes");

            migrationBuilder.Sql(
                """
                CREATE TRIGGER IF NOT EXISTS TR_Crosswords_Insert_CodeNotInQuizzes
                BEFORE INSERT ON Crosswords
                FOR EACH ROW
                WHEN EXISTS (SELECT 1 FROM Quizzes WHERE Code = NEW.Code)
                BEGIN
                    SELECT RAISE(ABORT, 'join code taken');
                END;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER IF NOT EXISTS TR_Crosswords_Update_CodeNotInQuizzes
                BEFORE UPDATE OF Code ON Crosswords
                FOR EACH ROW
                WHEN EXISTS (SELECT 1 FROM Quizzes WHERE Code = NEW.Code)
                BEGIN
                    SELECT RAISE(ABORT, 'join code taken');
                END;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER IF NOT EXISTS TR_Quizzes_Insert_CodeNotInCrosswords
                BEFORE INSERT ON Quizzes
                FOR EACH ROW
                WHEN EXISTS (SELECT 1 FROM Crosswords WHERE Code = NEW.Code)
                BEGIN
                    SELECT RAISE(ABORT, 'join code taken');
                END;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER IF NOT EXISTS TR_Quizzes_Update_CodeNotInCrosswords
                BEFORE UPDATE OF Code ON Quizzes
                FOR EACH ROW
                WHEN EXISTS (SELECT 1 FROM Crosswords WHERE Code = NEW.Code)
                BEGIN
                    SELECT RAISE(ABORT, 'join code taken');
                END;
                """);
        }
    }
}
