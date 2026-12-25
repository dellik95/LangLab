using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225134315_ExtractTranslationModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PendingTranslationGenerations",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "TranslationAdmissionStates",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "TranslationAttempt",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "TranslationEntries",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "TranslationProviderSettings",
            schema: "ai");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_Type_TranslationRetryAtUtc",
            schema: "ai",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "TranslationRetryAtUtc",
            schema: "ai",
            table: "OutboxMessages");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "TranslationRetryAtUtc",
            schema: "ai",
            table: "OutboxMessages",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PendingTranslationGenerations",
            schema: "ai",
            columns: table => new
            {
                Digest = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PendingTranslationGenerations", x => x.Digest);
            });

        migrationBuilder.CreateTable(
            name: "TranslationAdmissionStates",
            schema: "ai",
            columns: table => new
            {
                Name = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                LastProbeAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Revision = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationAdmissionStates", x => x.Name);
            });

        migrationBuilder.CreateTable(
            name: "TranslationAttempt",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatchItemIndex = table.Column<int>(type: "int", nullable: true),
                Characters = table.Column<int>(type: "int", nullable: false),
                CommandRequestId = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                CostUsd = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false),
                Currency = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false),
                DispatchedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                DurationMs = table.Column<int>(type: "int", nullable: false),
                FinalizedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Operation = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                PricePerMillionSnapshot = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Region = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Status = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                UnitType = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationAttempt", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TranslationEntries",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ChangeHistoryJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
                ContentType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Context = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExplanationJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                GenerationCostUsd = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false),
                IdentityKey = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                IsManual = table.Column<bool>(type: "bit", nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Model = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Operation = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: true),
                PromptVersion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(max)", nullable: false),
                QualityStatus = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false, defaultValue: "verified"),
                RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Revision = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SourceLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                SourceText = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                TranslatedText = table.Column<string>(type: "nvarchar(max)", maxLength: 12000, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TranslationProviderSettings",
            schema: "ai",
            columns: table => new
            {
                Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                AllowFallback = table.Column<bool>(type: "bit", nullable: false),
                CircuitFailures = table.Column<int>(type: "int", nullable: false),
                CircuitSeconds = table.Column<int>(type: "int", nullable: false),
                Enabled = table.Column<bool>(type: "bit", nullable: false),
                Endpoint = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Languages = table.Column<string>(type: "nvarchar(max)", nullable: false),
                MonthlyCharacterLimit = table.Column<long>(type: "bigint", nullable: false),
                PolicyHistoryJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
                PolicyRevision = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PricePerMillion = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: false),
                Priority = table.Column<int>(type: "int", nullable: false),
                Region = table.Column<string>(type: "nvarchar(max)", nullable: false),
                RequestsPerMinute = table.Column<int>(type: "int", nullable: false),
                RetryCount = table.Column<int>(type: "int", nullable: false),
                TimeoutSeconds = table.Column<int>(type: "int", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationProviderSettings", x => x.Name);
            });

        migrationBuilder.InsertData(
            schema: "ai",
            table: "TranslationAdmissionStates",
            columns: new[] { "Name", "LastProbeAtUtc", "Revision" },
            values: new object[,]
            {
                { "Azure", null, new Guid("00000000-0000-0000-0000-000000000000") },
                { "Google", null, new Guid("00000000-0000-0000-0000-000000000000") }
            });

        migrationBuilder.InsertData(
            schema: "ai",
            table: "TranslationProviderSettings",
            columns: new[] { "Name", "AllowFallback", "CircuitFailures", "CircuitSeconds", "Enabled", "Endpoint", "Languages", "MonthlyCharacterLimit", "PolicyHistoryJson", "PolicyRevision", "PricePerMillion", "Priority", "Region", "RequestsPerMinute", "RetryCount", "TimeoutSeconds", "UpdatedAtUtc", "UpdatedBy" },
            values: new object[,]
            {
                { "AI", true, 5, 30, true, "", "uk,en,es", 0L, "[]", new Guid("00000000-0000-0000-0000-000000000000"), 0m, 3, "", 0, 0, 15, null, null },
                { "Azure", true, 5, 30, true, "", "uk,en,es", 2000000L, "[]", new Guid("00000000-0000-0000-0000-000000000000"), 0m, 1, "", 0, 0, 15, null, null },
                { "Google", true, 5, 30, true, "", "uk,en,es", 450000L, "[]", new Guid("00000000-0000-0000-0000-000000000000"), 0m, 2, "", 0, 0, 15, null, null }
            });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Type_TranslationRetryAtUtc",
            schema: "ai",
            table: "OutboxMessages",
            columns: new[] { "Type", "TranslationRetryAtUtc" },
            filter: "[ProcessedAtUtc] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_PendingTranslationGenerations_ExpiresAtUtc",
            schema: "ai",
            table: "PendingTranslationGenerations",
            column: "ExpiresAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_TranslationAttempt_Provider_StartedAtUtc",
            schema: "ai",
            table: "TranslationAttempt",
            columns: new[] { "Provider", "StartedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationAttempt_Status_StartedAtUtc",
            schema: "ai",
            table: "TranslationAttempt",
            columns: new[] { "Status", "StartedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationAttempt_UserId_StartedAtUtc",
            schema: "ai",
            table: "TranslationAttempt",
            columns: new[] { "UserId", "StartedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationEntries_UserId_CreatedAtUtc",
            schema: "ai",
            table: "TranslationEntries",
            columns: new[] { "UserId", "CreatedAtUtc" });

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
    }
}
