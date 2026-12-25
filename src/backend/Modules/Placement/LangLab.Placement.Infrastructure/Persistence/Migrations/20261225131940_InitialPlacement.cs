using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Placement.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225131940_InitialPlacement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "placement");

        migrationBuilder.CreateTable(
            name: "DeletionReceipts",
            schema: "placement",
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
            name: "OutboxMessages",
            schema: "placement",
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
            name: "PlacementAttempts",
            schema: "placement",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                AssessmentRetries = table.Column<int>(type: "int", nullable: false),
                BankVersion = table.Column<int>(type: "int", nullable: false),
                UsedAiEvaluation = table.Column<bool>(type: "bit", nullable: false),
                CurrentBand = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                TotalPlannedQuestions = table.Column<int>(type: "int", nullable: false),
                RecommendedLevel = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                ScorePercent = table.Column<int>(type: "int", nullable: false),
                CorrectCount = table.Column<int>(type: "int", nullable: false),
                Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                StrengthsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                FocusAreasJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                BreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlacementAttempts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ProcessedMessages",
            schema: "placement",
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

        migrationBuilder.CreateTable(
            name: "PlacementAnswers",
            schema: "placement",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                QuestionId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                LevelBand = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Skill = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SelectedOptionIndex = table.Column<int>(type: "int", nullable: false),
                ResponseText = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: true),
                IsCorrect = table.Column<bool>(type: "bit", nullable: false),
                AnsweredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlacementAnswers", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlacementAnswers_PlacementAttempts_AttemptId",
                    column: x => x.AttemptId,
                    principalSchema: "placement",
                    principalTable: "PlacementAttempts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DedupeKey",
            schema: "placement",
            table: "OutboxMessages",
            column: "DedupeKey",
            unique: true,
            filter: "[DedupeKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAtUtc",
            schema: "placement",
            table: "OutboxMessages",
            column: "ProcessedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_PlacementAnswers_AttemptId_QuestionId",
            schema: "placement",
            table: "PlacementAnswers",
            columns: new[] { "AttemptId", "QuestionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlacementAttempts_UserId_TargetLanguage_Status_StartedAtUtc",
            schema: "placement",
            table: "PlacementAttempts",
            columns: new[] { "UserId", "TargetLanguage", "Status", "StartedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DeletionReceipts",
            schema: "placement");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "placement");

        migrationBuilder.DropTable(
            name: "PlacementAnswers",
            schema: "placement");

        migrationBuilder.DropTable(
            name: "ProcessedMessages",
            schema: "placement");

        migrationBuilder.DropTable(
            name: "PlacementAttempts",
            schema: "placement");
    }
}
