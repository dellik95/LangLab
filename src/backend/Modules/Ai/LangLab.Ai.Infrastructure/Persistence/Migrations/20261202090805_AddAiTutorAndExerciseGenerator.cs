using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202090805_AddAiTutorAndExerciseGenerator : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AiConversations",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Mode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                LastMessagePreview = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                MessageCount = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AiConversations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "GenerationJobs",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Topic = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                ExerciseType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                RequestedCount = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                PromptVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Model = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                ErrorCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                StartedSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                StartRequestKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GenerationJobs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AiMessages",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Role = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Sequence = table.Column<int>(type: "int", nullable: false),
                Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                ClientMessageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PromptVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Model = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                ErrorCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AiMessages", x => x.Id);
                table.ForeignKey(
                    name: "FK_AiMessages_AiConversations_ConversationId",
                    column: x => x.ConversationId,
                    principalSchema: "ai",
                    principalTable: "AiConversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "GeneratedExercises",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                ExerciseType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Difficulty = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                AccentPolicy = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Direction = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Topic = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                Prompt = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Hint = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Explanation = table.Column<string>(type: "nvarchar(max)", nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                AnswerKeyJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                AiAuthorAttribution = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                ReviewStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GeneratedExercises", x => x.Id);
                table.ForeignKey(
                    name: "FK_GeneratedExercises_GenerationJobs_JobId",
                    column: x => x.JobId,
                    principalSchema: "ai",
                    principalTable: "GenerationJobs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AiConversations_OwnerId_UpdatedAtUtc",
            schema: "ai",
            table: "AiConversations",
            columns: new[] { "OwnerId", "UpdatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AiMessages_ConversationId_ClientMessageId",
            schema: "ai",
            table: "AiMessages",
            columns: new[] { "ConversationId", "ClientMessageId" },
            unique: true,
            filter: "[ClientMessageId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AiMessages_ConversationId_Sequence",
            schema: "ai",
            table: "AiMessages",
            columns: new[] { "ConversationId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GeneratedExercises_JobId_Position",
            schema: "ai",
            table: "GeneratedExercises",
            columns: new[] { "JobId", "Position" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GenerationJobs_UserId_CreatedAtUtc",
            schema: "ai",
            table: "GenerationJobs",
            columns: new[] { "UserId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_GenerationJobs_UserId_RequestId",
            schema: "ai",
            table: "GenerationJobs",
            columns: new[] { "UserId", "RequestId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AiMessages",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "GeneratedExercises",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "AiConversations",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "GenerationJobs",
            schema: "ai");
    }
}
