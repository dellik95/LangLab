using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225131946_ExtractPlacementModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PlacementAnswers",
            schema: "content");

        migrationBuilder.DropTable(
            name: "PlacementAttempts",
            schema: "content");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PlacementAttempts",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AssessmentRetries = table.Column<int>(type: "int", nullable: false),
                BankVersion = table.Column<int>(type: "int", nullable: false),
                BreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CorrectCount = table.Column<int>(type: "int", nullable: false),
                CurrentBand = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                FocusAreasJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                RecommendedLevel = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                ScorePercent = table.Column<int>(type: "int", nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                StrengthsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                TotalPlannedQuestions = table.Column<int>(type: "int", nullable: false),
                UsedAiEvaluation = table.Column<bool>(type: "bit", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlacementAttempts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlacementAnswers",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AnsweredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                IsCorrect = table.Column<bool>(type: "bit", nullable: false),
                LevelBand = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                QuestionId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ResponseText = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: true),
                SelectedOptionIndex = table.Column<int>(type: "int", nullable: false),
                Skill = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlacementAnswers", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlacementAnswers_PlacementAttempts_AttemptId",
                    column: x => x.AttemptId,
                    principalSchema: "content",
                    principalTable: "PlacementAttempts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PlacementAnswers_AttemptId_QuestionId",
            schema: "content",
            table: "PlacementAnswers",
            columns: new[] { "AttemptId", "QuestionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlacementAttempts_UserId_TargetLanguage_Status_StartedAtUtc",
            schema: "content",
            table: "PlacementAttempts",
            columns: new[] { "UserId", "TargetLanguage", "Status", "StartedAtUtc" });
    }
}
