using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222210753_TrackDictionaryTranslationLocale : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_UserWords_UserId_LexemeId",
            schema: "content",
            table: "UserWords");

        migrationBuilder.AddColumn<string>(
            name: "InstructionLocale",
            schema: "content",
            table: "UserWords",
            type: "nvarchar(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "NormalizedLemma",
            schema: "content",
            table: "UserWords",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: true,
            collation: "Latin1_General_100_BIN2");

        migrationBuilder.CreateIndex(
            name: "IX_UserWords_UserId_LexemeId_InstructionLocale",
            schema: "content",
            table: "UserWords",
            columns: new[] { "UserId", "LexemeId", "InstructionLocale" },
            unique: true,
            filter: "[LexemeId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserWords_UserId_TargetLanguage_InstructionLocale_NormalizedLemma",
            schema: "content",
            table: "UserWords",
            columns: new[] { "UserId", "TargetLanguage", "InstructionLocale", "NormalizedLemma" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The previous unique index cannot represent two locales for the same lexeme.
        migrationBuilder.Sql("""
            IF EXISTS (
                SELECT 1 FROM [content].[UserWords]
                WHERE [LexemeId] IS NOT NULL
                GROUP BY [UserId], [LexemeId] HAVING COUNT(*) > 1
            )
                THROW 51000, 'Resolve multi-locale vocabulary entries before reverting this migration.', 1;
            """);

        migrationBuilder.DropIndex(
            name: "IX_UserWords_UserId_LexemeId_InstructionLocale",
            schema: "content",
            table: "UserWords");

        migrationBuilder.DropIndex(
            name: "IX_UserWords_UserId_TargetLanguage_InstructionLocale_NormalizedLemma",
            schema: "content",
            table: "UserWords");

        migrationBuilder.DropColumn(
            name: "InstructionLocale",
            schema: "content",
            table: "UserWords");

        migrationBuilder.DropColumn(
            name: "NormalizedLemma",
            schema: "content",
            table: "UserWords");

        migrationBuilder.CreateIndex(
            name: "IX_UserWords_UserId_LexemeId",
            schema: "content",
            table: "UserWords",
            columns: new[] { "UserId", "LexemeId" },
            unique: true,
            filter: "[LexemeId] IS NOT NULL");
    }
}
