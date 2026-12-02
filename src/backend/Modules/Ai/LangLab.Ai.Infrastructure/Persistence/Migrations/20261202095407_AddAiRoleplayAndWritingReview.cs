using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202095407_AddAiRoleplayAndWritingReview : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RoleplaySessions",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ScenarioId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ScenarioVersion = table.Column<int>(type: "int", nullable: false),
                ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                CompletedMissionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SummaryJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                FinishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoleplaySessions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WritingReviews",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                WritingType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SourceText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SourceVersion = table.Column<int>(type: "int", nullable: false),
                CorrectedText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OverallScore = table.Column<int>(type: "int", nullable: false),
                GrammarScore = table.Column<int>(type: "int", nullable: false),
                VocabularyScore = table.Column<int>(type: "int", nullable: false),
                CoherenceScore = table.Column<int>(type: "int", nullable: false),
                StyleScore = table.Column<int>(type: "int", nullable: false),
                SummaryFeedback = table.Column<string>(type: "nvarchar(max)", nullable: false),
                AnnotationsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                PromptVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Model = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WritingReviews", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RoleplaySessions_ConversationId",
            schema: "ai",
            table: "RoleplaySessions",
            column: "ConversationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RoleplaySessions_OwnerUserId_UpdatedAtUtc",
            schema: "ai",
            table: "RoleplaySessions",
            columns: new[] { "OwnerUserId", "UpdatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_WritingReviews_OwnerUserId_CreatedAtUtc",
            schema: "ai",
            table: "WritingReviews",
            columns: new[] { "OwnerUserId", "CreatedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RoleplaySessions",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "WritingReviews",
            schema: "ai");
    }
}
