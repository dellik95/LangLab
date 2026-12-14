using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214134742_VersionLessonActionsAndLanguageStats : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_LearningActivities_EventId",
            schema: "content",
            table: "LearningActivities");

        migrationBuilder.AddColumn<byte[]>(
            name: "RowVersion",
            schema: "content",
            table: "UserLanguageStats",
            type: "rowversion",
            rowVersion: true,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "content",
            table: "OfflineSyncEvents",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LastActionAtUtc",
            schema: "content",
            table: "LessonProgresses",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "content",
            table: "LearningActivities",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_LearningActivities_UserId_EventId",
            schema: "content",
            table: "LearningActivities",
            columns: new[] { "UserId", "EventId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_LearningActivities_UserId_EventId",
            schema: "content",
            table: "LearningActivities");

        migrationBuilder.DropColumn(
            name: "RowVersion",
            schema: "content",
            table: "UserLanguageStats");

        migrationBuilder.DropColumn(
            name: "PayloadHash",
            schema: "content",
            table: "OfflineSyncEvents");

        migrationBuilder.DropColumn(
            name: "LastActionAtUtc",
            schema: "content",
            table: "LessonProgresses");

        migrationBuilder.DropColumn(
            name: "PayloadHash",
            schema: "content",
            table: "LearningActivities");

        migrationBuilder.CreateIndex(
            name: "IX_LearningActivities_EventId",
            schema: "content",
            table: "LearningActivities",
            column: "EventId",
            unique: true);
    }
}
