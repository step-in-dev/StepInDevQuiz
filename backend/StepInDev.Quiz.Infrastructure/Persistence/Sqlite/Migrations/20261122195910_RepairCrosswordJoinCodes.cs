using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StepInDev.Quiz.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class RepairCrosswordJoinCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            for (var attempt = 0; attempt < 8; attempt++)
            {
                migrationBuilder.Sql(
                    """
                    UPDATE Crosswords
                    SET Code = replace(replace(upper(substr(hex(randomblob(3)), 1, 6)), '0', 'G'), '1', 'H')
                    WHERE Code IN (SELECT Code FROM Quizzes)
                       OR rowid NOT IN (SELECT MIN(rowid) FROM Crosswords GROUP BY Code);
                    """);
            }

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS TR_Quizzes_Update_CodeNotInCrosswords;
                DROP TRIGGER IF EXISTS TR_Quizzes_Insert_CodeNotInCrosswords;
                DROP TRIGGER IF EXISTS TR_Crosswords_Update_CodeNotInQuizzes;
                DROP TRIGGER IF EXISTS TR_Crosswords_Insert_CodeNotInQuizzes;
                """);
        }
    }
}
