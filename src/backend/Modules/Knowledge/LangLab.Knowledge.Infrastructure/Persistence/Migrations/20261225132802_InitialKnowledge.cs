using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Knowledge.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225132802_InitialKnowledge : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "knowledge");

        migrationBuilder.CreateTable(
            name: "DeletionReceipts",
            schema: "knowledge",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RecordsDeleted = table.Column<int>(type: "int", nullable: false),
                RecordsAnonymized = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DeletionReceipts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "KnowledgeChunks",
            schema: "knowledge",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Visibility = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Title = table.Column<string>(type: "nvarchar(402)", maxLength: 402, nullable: false),
                ContentText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TextHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                EmbeddingModel = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TokensJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                ActivePosition = table.Column<int>(type: "int", nullable: true),
                VectorPendingSinceUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                IndexedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                VectorSynced = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KnowledgeChunks", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "knowledge",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RetryCount = table.Column<int>(type: "int", nullable: false),
                Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                DedupeKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ProcessedMessages",
            schema: "knowledge",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                HandlerName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProcessedMessages", x => new { x.MessageId, x.HandlerName });
            });

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_LessonId_ActivePosition",
            schema: "knowledge",
            table: "KnowledgeChunks",
            columns: new[] { "LessonId", "ActivePosition" },
            unique: true,
            filter: "[ActivePosition] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_LessonId_Id",
            schema: "knowledge",
            table: "KnowledgeChunks",
            columns: new[] { "LessonId", "Id" },
            filter: "[VectorSynced] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_LessonId_IsActive",
            schema: "knowledge",
            table: "KnowledgeChunks",
            columns: new[] { "LessonId", "IsActive" });

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_TargetLanguage_IsActive_Visibility",
            schema: "knowledge",
            table: "KnowledgeChunks",
            columns: new[] { "TargetLanguage", "IsActive", "Visibility" });

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_TextHash",
            schema: "knowledge",
            table: "KnowledgeChunks",
            column: "TextHash");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DedupeKey",
            schema: "knowledge",
            table: "OutboxMessages",
            column: "DedupeKey",
            unique: true,
            filter: "[DedupeKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAtUtc",
            schema: "knowledge",
            table: "OutboxMessages",
            column: "ProcessedAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DeletionReceipts",
            schema: "knowledge");

        migrationBuilder.DropTable(
            name: "KnowledgeChunks",
            schema: "knowledge");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "knowledge");

        migrationBuilder.DropTable(
            name: "ProcessedMessages",
            schema: "knowledge");
    }
}
