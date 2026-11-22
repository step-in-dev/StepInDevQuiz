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
                UPDATE Crosswords
                SET Code = replace(replace(upper(substr(replace(Id, '-', ''), 1, 6)), '0', 'G'), '1', 'H')
                WHERE Code = '';
                """);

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

            migrationBuilder.CreateIndex(
                name: "IX_Crosswords_Code",
                table: "Crosswords",
                column: "Code",
                unique: true);

            migrationBuilder.Sql(
                """
                CREATE TRIGGER TR_Crosswords_Insert_CodeNotInQuizzes
                BEFORE INSERT ON Crosswords
                FOR EACH ROW
                WHEN EXISTS (SELECT 1 FROM Quizzes WHERE Code = NEW.Code)
                BEGIN
                    SELECT RAISE(ABORT, 'join code taken');
                END;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER TR_Crosswords_Update_CodeNotInQuizzes
                BEFORE UPDATE OF Code ON Crosswords
                FOR EACH ROW
                WHEN EXISTS (SELECT 1 FROM Quizzes WHERE Code = NEW.Code)
                BEGIN
                    SELECT RAISE(ABORT, 'join code taken');
                END;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER TR_Quizzes_Insert_CodeNotInCrosswords
                BEFORE INSERT ON Quizzes
                FOR EACH ROW
                WHEN EXISTS (SELECT 1 FROM Crosswords WHERE Code = NEW.Code)
                BEGIN
                    SELECT RAISE(ABORT, 'join code taken');
                END;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER TR_Quizzes_Update_CodeNotInCrosswords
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

            migrationBuilder.DropIndex(
                name: "IX_Crosswords_Code",
                table: "Crosswords");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Crosswords");
        }
    }
}
