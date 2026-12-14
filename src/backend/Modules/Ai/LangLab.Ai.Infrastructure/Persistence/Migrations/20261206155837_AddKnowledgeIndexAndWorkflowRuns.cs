using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206155837_AddKnowledgeIndexAndWorkflowRuns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AgentWorkflowRuns",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ParentRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                WorkflowKind = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                StepsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TotalTokens = table.Column<int>(type: "int", nullable: false),
                BudgetLimitTokens = table.Column<int>(type: "int", nullable: false),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentWorkflowRuns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "KnowledgeChunks",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Visibility = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                ContentText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TextHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                EmbeddingModel = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TokensJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                IndexedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KnowledgeChunks", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AgentWorkflowRuns_TraceId",
            schema: "ai",
            table: "AgentWorkflowRuns",
            column: "TraceId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentWorkflowRuns_UserId_CreatedAtUtc",
            schema: "ai",
            table: "AgentWorkflowRuns",
            columns: new[] { "UserId", "CreatedAtUtc" });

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

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AgentWorkflowRuns",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "KnowledgeChunks",
            schema: "ai");
    }
}
