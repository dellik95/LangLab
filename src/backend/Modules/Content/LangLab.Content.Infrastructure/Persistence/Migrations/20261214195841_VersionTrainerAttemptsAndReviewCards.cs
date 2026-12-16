using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214195841_VersionTrainerAttemptsAndReviewCards : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ExpectedVersion",
            schema: "content",
            table: "WordReviewEvents",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "NextState",
            schema: "content",
            table: "WordReviewEvents",
            type: "nvarchar(24)",
            maxLength: 24,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ResultVersion",
            schema: "content",
            table: "WordReviewEvents",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Version",
            schema: "content",
            table: "UserWordReviewStates",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Guid>(
            name: "TrainerGeneration",
            schema: "content",
            table: "LessonProgresses",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [content].[LessonProgresses] WHERE TrainerGeneration <> '00000000-0000-0000-0000-000000000000')
                OR EXISTS (SELECT 1 FROM [content].[WordReviewEvents] WHERE ResultVersion IS NOT NULL)
                OR EXISTS (SELECT 1 FROM [content].[UserWordReviewStates] WHERE Version > 0)
                THROW 51008, 'Preserve trainer generations and review receipts before reverting Content.', 1;
            """);

        migrationBuilder.DropColumn(
            name: "ExpectedVersion",
            schema: "content",
            table: "WordReviewEvents");

        migrationBuilder.DropColumn(
            name: "NextState",
            schema: "content",
            table: "WordReviewEvents");

        migrationBuilder.DropColumn(
            name: "ResultVersion",
            schema: "content",
            table: "WordReviewEvents");

        migrationBuilder.DropColumn(
            name: "Version",
            schema: "content",
            table: "UserWordReviewStates");

        migrationBuilder.DropColumn(
            name: "TrainerGeneration",
            schema: "content",
            table: "LessonProgresses");
    }
}
