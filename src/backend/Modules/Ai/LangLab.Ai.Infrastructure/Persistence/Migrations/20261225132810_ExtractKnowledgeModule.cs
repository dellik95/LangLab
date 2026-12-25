using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225132810_ExtractKnowledgeModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "KnowledgeChunks",
            schema: "ai");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "KnowledgeChunks",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ActivePosition = table.Column<int>(type: "int", nullable: true),
                ContentText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EmbeddingModel = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                IndexedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                TextHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Title = table.Column<string>(type: "nvarchar(402)", maxLength: 402, nullable: false),
                TokensJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                VectorPendingSinceUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                VectorSynced = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                Visibility = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KnowledgeChunks", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_LessonId_ActivePosition",
            schema: "ai",
            table: "KnowledgeChunks",
            columns: new[] { "LessonId", "ActivePosition" },
            unique: true,
            filter: "[ActivePosition] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_LessonId_Id",
            schema: "ai",
            table: "KnowledgeChunks",
            columns: new[] { "LessonId", "Id" },
            filter: "[VectorSynced] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_LessonId_IsActive",
            schema: "ai",
            table: "KnowledgeChunks",
            columns: new[] { "LessonId", "IsActive" });

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_TargetLanguage_IsActive_Visibility",
            schema: "ai",
            table: "KnowledgeChunks",
            columns: new[] { "TargetLanguage", "IsActive", "Visibility" });

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_TextHash",
            schema: "ai",
            table: "KnowledgeChunks",
            column: "TextHash");
    }
}
