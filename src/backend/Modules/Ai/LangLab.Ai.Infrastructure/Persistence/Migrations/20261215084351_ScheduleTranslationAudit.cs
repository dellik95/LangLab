using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261215084351_ScheduleTranslationAudit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "TranslationRetryAtUtc",
            schema: "ai",
            table: "OutboxMessages",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Type_TranslationRetryAtUtc",
            schema: "ai",
            table: "OutboxMessages",
            columns: new[] { "Type", "TranslationRetryAtUtc" },
            filter: "[ProcessedAtUtc] IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_Type_TranslationRetryAtUtc",
            schema: "ai",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "TranslationRetryAtUtc",
            schema: "ai",
            table: "OutboxMessages");
    }
}
