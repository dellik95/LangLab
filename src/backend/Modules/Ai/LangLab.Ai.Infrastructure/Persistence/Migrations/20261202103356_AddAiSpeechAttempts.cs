using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202103356_AddAiSpeechAttempts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SpeechAttempts",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                PromptId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ExpectedText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                AudioContentType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                AudioData = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                AudioByteSize = table.Column<int>(type: "int", nullable: false),
                ConsentAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Transcript = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                OverallScore = table.Column<int>(type: "int", nullable: false),
                AccuracyScore = table.Column<int>(type: "int", nullable: false),
                FluencyScore = table.Column<int>(type: "int", nullable: false),
                SummaryFeedback = table.Column<string>(type: "nvarchar(max)", nullable: false),
                FeedbackJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                PromptVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Model = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AudioDeletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SpeechAttempts", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SpeechAttempts_ExpiresAtUtc_AudioDeletedAtUtc",
            schema: "ai",
            table: "SpeechAttempts",
            columns: new[] { "ExpiresAtUtc", "AudioDeletedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_SpeechAttempts_OwnerUserId_CreatedAtUtc",
            schema: "ai",
            table: "SpeechAttempts",
            columns: new[] { "OwnerUserId", "CreatedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SpeechAttempts",
            schema: "ai");
    }
}
