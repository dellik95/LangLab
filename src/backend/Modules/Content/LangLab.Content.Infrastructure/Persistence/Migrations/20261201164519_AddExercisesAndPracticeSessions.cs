using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201164519_AddExercisesAndPracticeSessions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Exercises",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelScale = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Type = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Difficulty = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                AccentPolicy = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Direction = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Topic = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Prompt = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                Hint = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Explanation = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                AnswerKeyJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SourceKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Version = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Exercises", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ExerciseSessions",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CourseSlug = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                Mode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                SourceSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LastActivityAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                TotalItems = table.Column<int>(type: "int", nullable: false),
                CorrectItems = table.Column<int>(type: "int", nullable: false),
                ScorePercent = table.Column<int>(type: "int", nullable: false),
                XpAwarded = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExerciseSessions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ExerciseOptions",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExerciseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Text = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                Position = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExerciseOptions", x => x.Id);
                table.ForeignKey(
                    name: "FK_ExerciseOptions_Exercises_ExerciseId",
                    column: x => x.ExerciseId,
                    principalSchema: "content",
                    principalTable: "Exercises",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "LessonExercises",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExerciseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LessonExercises", x => x.Id);
                table.ForeignKey(
                    name: "FK_LessonExercises_Exercises_ExerciseId",
                    column: x => x.ExerciseId,
                    principalSchema: "content",
                    principalTable: "Exercises",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_LessonExercises_Lessons_LessonId",
                    column: x => x.LessonId,
                    principalSchema: "content",
                    principalTable: "Lessons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ExerciseAttempts",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SessionItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SubmittedAnswerJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Score = table.Column<double>(type: "float", nullable: false),
                IsCorrect = table.Column<bool>(type: "bit", nullable: false),
                UsedHint = table.Column<bool>(type: "bit", nullable: false),
                AccentWarning = table.Column<bool>(type: "bit", nullable: false),
                FeedbackJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExerciseAttempts", x => x.Id);
                table.ForeignKey(
                    name: "FK_ExerciseAttempts_ExerciseSessions_SessionId",
                    column: x => x.SessionId,
                    principalSchema: "content",
                    principalTable: "ExerciseSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ExerciseSessionItems",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExerciseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExerciseVersion = table.Column<int>(type: "int", nullable: false),
                ExerciseType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                AccentPolicy = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                PromptSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                AnswerKeySnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsAnswered = table.Column<bool>(type: "bit", nullable: false),
                IsCorrect = table.Column<bool>(type: "bit", nullable: false),
                Score = table.Column<double>(type: "float", nullable: false),
                UsedHint = table.Column<bool>(type: "bit", nullable: false),
                AccentWarning = table.Column<bool>(type: "bit", nullable: false),
                LastFeedbackJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExerciseSessionItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_ExerciseSessionItems_ExerciseSessions_SessionId",
                    column: x => x.SessionId,
                    principalSchema: "content",
                    principalTable: "ExerciseSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseAttempts_SessionId_RequestId",
            schema: "content",
            table: "ExerciseAttempts",
            columns: new[] { "SessionId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseAttempts_SessionItemId",
            schema: "content",
            table: "ExerciseAttempts",
            column: "SessionItemId");

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseOptions_ExerciseId_Position",
            schema: "content",
            table: "ExerciseOptions",
            columns: new[] { "ExerciseId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_Exercises_SourceKey",
            schema: "content",
            table: "Exercises",
            column: "SourceKey",
            unique: true,
            filter: "[SourceKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Exercises_TargetLanguage_Status_Type_LevelCode",
            schema: "content",
            table: "Exercises",
            columns: new[] { "TargetLanguage", "Status", "Type", "LevelCode" });

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseSessionItems_SessionId_Position",
            schema: "content",
            table: "ExerciseSessionItems",
            columns: new[] { "SessionId", "Position" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseSessions_UserId_TargetLanguage_Status_LastActivityAtUtc",
            schema: "content",
            table: "ExerciseSessions",
            columns: new[] { "UserId", "TargetLanguage", "Status", "LastActivityAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_LessonExercises_ExerciseId",
            schema: "content",
            table: "LessonExercises",
            column: "ExerciseId");

        migrationBuilder.CreateIndex(
            name: "IX_LessonExercises_LessonId_ExerciseId",
            schema: "content",
            table: "LessonExercises",
            columns: new[] { "LessonId", "ExerciseId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LessonExercises_LessonId_Position",
            schema: "content",
            table: "LessonExercises",
            columns: new[] { "LessonId", "Position" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ExerciseAttempts",
            schema: "content");

        migrationBuilder.DropTable(
            name: "ExerciseOptions",
            schema: "content");

        migrationBuilder.DropTable(
            name: "ExerciseSessionItems",
            schema: "content");

        migrationBuilder.DropTable(
            name: "LessonExercises",
            schema: "content");

        migrationBuilder.DropTable(
            name: "ExerciseSessions",
            schema: "content");

        migrationBuilder.DropTable(
            name: "Exercises",
            schema: "content");
    }
}
