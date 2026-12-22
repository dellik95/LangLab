using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222163931_TrackTranslationBudgetsAndSpeechAnalysis : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "UserId",
            schema: "ai",
            table: "TranslationAttempt",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AlterColumn<int>(
            name: "FluencyScore",
            schema: "ai",
            table: "SpeechAttempts",
            type: "int",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "int");

        migrationBuilder.AddColumn<bool>(
            name: "HasSpeechAnalysis",
            schema: "ai",
            table: "SpeechAttempts",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "IX_TranslationAttempt_UserId_StartedAtUtc",
            schema: "ai",
            table: "TranslationAttempt",
            columns: new[] { "UserId", "StartedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_TranslationAttempt_UserId_StartedAtUtc",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "UserId",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "HasSpeechAnalysis",
            schema: "ai",
            table: "SpeechAttempts");

        migrationBuilder.AlterColumn<int>(
            name: "FluencyScore",
            schema: "ai",
            table: "SpeechAttempts",
            type: "int",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "int",
            oldNullable: true);
    }
}
