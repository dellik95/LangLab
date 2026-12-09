using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261207174147_PersistentTranslations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_TranslationEntries_UserId_RequestId",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.AlterColumn<string>(
            name: "TranslatedText",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(max)",
            maxLength: 12000,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(1500)",
            oldMaxLength: 1500);

        migrationBuilder.AlterColumn<string>(
            name: "SourceText",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(4000)",
            maxLength: 4000,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(500)",
            oldMaxLength: 500);

        migrationBuilder.AddColumn<string>(
            name: "ChangeHistoryJson",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "ContentType",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "Context",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<decimal>(
            name: "GenerationCostUsd",
            schema: "ai",
            table: "TranslationEntries",
            type: "decimal(18,8)",
            precision: 18,
            scale: 8,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "IdentityKey",
            schema: "ai",
            table: "TranslationEntries",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsManual",
            schema: "ai",
            table: "TranslationEntries",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "Model",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "PromptVersion",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "Provider",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<Guid>(
            name: "Revision",
            schema: "ai",
            table: "TranslationEntries",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "UpdatedAtUtc",
            schema: "ai",
            table: "TranslationEntries",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "TranslationAttempt",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Characters = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CostUsd = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false),
                DurationMs = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationAttempt", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TranslationProviderSettings",
            schema: "ai",
            columns: table => new
            {
                Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Enabled = table.Column<bool>(type: "bit", nullable: false),
                AllowFallback = table.Column<bool>(type: "bit", nullable: false),
                Endpoint = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Priority = table.Column<int>(type: "int", nullable: false),
                TimeoutSeconds = table.Column<int>(type: "int", nullable: false),
                RetryCount = table.Column<int>(type: "int", nullable: false),
                RequestsPerMinute = table.Column<int>(type: "int", nullable: false),
                CircuitFailures = table.Column<int>(type: "int", nullable: false),
                CircuitSeconds = table.Column<int>(type: "int", nullable: false),
                Languages = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Region = table.Column<string>(type: "nvarchar(max)", nullable: false),
                MonthlyCharacterLimit = table.Column<long>(type: "bigint", nullable: false),
                PricePerMillion = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationProviderSettings", x => x.Name);
            });

        migrationBuilder.InsertData(
            schema: "ai",
            table: "TranslationProviderSettings",
            columns: new[] { "Name", "AllowFallback", "CircuitFailures", "CircuitSeconds", "Enabled", "Endpoint", "Languages", "MonthlyCharacterLimit", "PricePerMillion", "Priority", "Region", "RequestsPerMinute", "RetryCount", "TimeoutSeconds" },
            values: new object[,]
            {
                { "AI", true, 5, 30, true, "", "uk,en,es", 0L, 0m, 3, "", 0, 0, 15 },
                { "Azure", true, 5, 30, true, "", "uk,en,es", 2000000L, 0m, 1, "", 0, 0, 15 },
                { "Google", true, 5, 30, true, "", "uk,en,es", 0L, 0m, 2, "", 0, 0, 15 }
            });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationEntries_UserId_IdentityKey",
            schema: "ai",
            table: "TranslationEntries",
            columns: new[] { "UserId", "IdentityKey" },
            unique: true,
            filter: "[IdentityKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_TranslationEntries_UserId_RequestId",
            schema: "ai",
            table: "TranslationEntries",
            columns: new[] { "UserId", "RequestId" });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationAttempt_Provider_StartedAtUtc",
            schema: "ai",
            table: "TranslationAttempt",
            columns: new[] { "Provider", "StartedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TranslationAttempt",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "TranslationProviderSettings",
            schema: "ai");

        migrationBuilder.DropIndex(
            name: "IX_TranslationEntries_UserId_IdentityKey",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropIndex(
            name: "IX_TranslationEntries_UserId_RequestId",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "ChangeHistoryJson",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "ContentType",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "Context",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "GenerationCostUsd",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "IdentityKey",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "IsManual",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "Model",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "PromptVersion",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "Provider",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "Revision",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "UpdatedAtUtc",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.AlterColumn<string>(
            name: "TranslatedText",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(1500)",
            maxLength: 1500,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldMaxLength: 12000);

        migrationBuilder.AlterColumn<string>(
            name: "SourceText",
            schema: "ai",
            table: "TranslationEntries",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(4000)",
            oldMaxLength: 4000);

        migrationBuilder.CreateIndex(
            name: "IX_TranslationEntries_UserId_RequestId",
            schema: "ai",
            table: "TranslationEntries",
            columns: new[] { "UserId", "RequestId" },
            unique: true);
    }
}
