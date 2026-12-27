using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261227104925_AddVocabularyDecks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VocabularyDecks",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                Icon = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Color = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                IsPinned = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VocabularyDecks", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "VocabularyDeckItems",
            schema: "content",
            columns: table => new
            {
                DeckId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserWordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                AddedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VocabularyDeckItems", x => new { x.DeckId, x.UserWordId });
                table.ForeignKey(
                    name: "FK_VocabularyDeckItems_UserWords_UserWordId",
                    column: x => x.UserWordId,
                    principalSchema: "content",
                    principalTable: "UserWords",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_VocabularyDeckItems_VocabularyDecks_DeckId",
                    column: x => x.DeckId,
                    principalSchema: "content",
                    principalTable: "VocabularyDecks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_VocabularyDeckItems_UserWordId",
            schema: "content",
            table: "VocabularyDeckItems",
            column: "UserWordId");

        migrationBuilder.CreateIndex(
            name: "IX_VocabularyDecks_UserId_TargetLanguage_IsPinned_UpdatedAtUtc",
            schema: "content",
            table: "VocabularyDecks",
            columns: new[] { "UserId", "TargetLanguage", "IsPinned", "UpdatedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "VocabularyDeckItems",
            schema: "content");

        migrationBuilder.DropTable(
            name: "VocabularyDecks",
            schema: "content");
    }
}
