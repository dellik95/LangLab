using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201161636_AddProgressXpAndStreaks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ActiveDurationSec",
            schema: "content",
            table: "LessonProgresses",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "LastSectionId",
            schema: "content",
            table: "LessonProgresses",
            type: "nvarchar(128)",
            maxLength: 128,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Version",
            schema: "content",
            table: "LessonProgresses",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "LearningActivities",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LocalDate = table.Column<DateOnly>(type: "date", nullable: false),
                Timezone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DurationSec = table.Column<int>(type: "int", nullable: false),
                EventId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LearningActivities", x => x.Id);
                table.ForeignKey(
                    name: "FK_LearningActivities_Lessons_LessonId",
                    column: x => x.LessonId,
                    principalSchema: "content",
                    principalTable: "Lessons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserLanguageStats",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                TotalXp = table.Column<int>(type: "int", nullable: false),
                CurrentStreak = table.Column<int>(type: "int", nullable: false),
                LongestStreak = table.Column<int>(type: "int", nullable: false),
                LastActivityLocalDate = table.Column<DateOnly>(type: "date", nullable: true),
                StreakFreezes = table.Column<int>(type: "int", nullable: false),
                CompletedLessonsCount = table.Column<int>(type: "int", nullable: false),
                TotalStudySeconds = table.Column<int>(type: "int", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserLanguageStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "XpTransactions",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                EventType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                RuleVersion = table.Column<int>(type: "int", nullable: false),
                Delta = table.Column<int>(type: "int", nullable: false),
                EventKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                LocalDate = table.Column<DateOnly>(type: "date", nullable: false),
                Timezone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_XpTransactions", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_LearningActivities_EventId",
            schema: "content",
            table: "LearningActivities",
            column: "EventId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LearningActivities_LessonId",
            schema: "content",
            table: "LearningActivities",
            column: "LessonId");

        migrationBuilder.CreateIndex(
            name: "IX_LearningActivities_UserId_TargetLanguage_LocalDate",
            schema: "content",
            table: "LearningActivities",
            columns: new[] { "UserId", "TargetLanguage", "LocalDate" });

        migrationBuilder.CreateIndex(
            name: "IX_UserLanguageStats_UserId_TargetLanguage",
            schema: "content",
            table: "UserLanguageStats",
            columns: new[] { "UserId", "TargetLanguage" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_XpTransactions_UserId_EventKey",
            schema: "content",
            table: "XpTransactions",
            columns: new[] { "UserId", "EventKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_XpTransactions_UserId_TargetLanguage_LocalDate",
            schema: "content",
            table: "XpTransactions",
            columns: new[] { "UserId", "TargetLanguage", "LocalDate" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "LearningActivities",
            schema: "content");

        migrationBuilder.DropTable(
            name: "UserLanguageStats",
            schema: "content");

        migrationBuilder.DropTable(
            name: "XpTransactions",
            schema: "content");

        migrationBuilder.DropColumn(
            name: "ActiveDurationSec",
            schema: "content",
            table: "LessonProgresses");

        migrationBuilder.DropColumn(
            name: "LastSectionId",
            schema: "content",
            table: "LessonProgresses");

        migrationBuilder.DropColumn(
            name: "Version",
            schema: "content",
            table: "LessonProgresses");
    }
}
