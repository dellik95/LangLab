using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LangLab.Translation.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225134305_InitialTranslation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "translation");

        migrationBuilder.CreateTable(
            name: "DeletionReceipts",
            schema: "translation",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RecordsDeleted = table.Column<int>(type: "int", nullable: false),
                RecordsAnonymized = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DeletionReceipts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "translation",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RetryCount = table.Column<int>(type: "int", nullable: false),
                Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                DedupeKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                TranslationRetryAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PendingTranslationGenerations",
            schema: "translation",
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
            name: "ProcessedMessages",
            schema: "translation",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                HandlerName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProcessedMessages", x => new { x.MessageId, x.HandlerName });
            });

        migrationBuilder.CreateTable(
            name: "TranslationAdmissionStates",
            schema: "translation",
            columns: table => new
            {
                Name = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                Revision = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LastProbeAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationAdmissionStates", x => x.Name);
            });

        migrationBuilder.CreateTable(
            name: "TranslationAttempt",
            schema: "translation",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Operation = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                Region = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                CommandRequestId = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                BatchItemIndex = table.Column<int>(type: "int", nullable: true),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DispatchedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                FinalizedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Characters = table.Column<int>(type: "int", nullable: false),
                UnitType = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                PricePerMillionSnapshot = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: false),
                Currency = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false),
                Status = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                CostUsd = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false),
                DurationMs = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationAttempt", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TranslationEntries",
            schema: "translation",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SourceLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                SourceText = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                TranslatedText = table.Column<string>(type: "nvarchar(max)", maxLength: 12000, nullable: false),
                ExplanationJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Operation = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: true),
                QualityStatus = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false, defaultValue: "verified"),
                IdentityKey = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                ContentType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Context = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Model = table.Column<string>(type: "nvarchar(max)", nullable: false),
                PromptVersion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                IsManual = table.Column<bool>(type: "bit", nullable: false),
                Revision = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                GenerationCostUsd = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false),
                ChangeHistoryJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TranslationProviderSettings",
            schema: "translation",
            columns: table => new
            {
                Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                PolicyRevision = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                PolicyHistoryJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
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
            schema: "translation",
            table: "TranslationAdmissionStates",
            columns: new[] { "Name", "LastProbeAtUtc", "Revision" },
            values: new object[,]
            {
                { "Azure", null, new Guid("00000000-0000-0000-0000-000000000000") },
                { "Google", null, new Guid("00000000-0000-0000-0000-000000000000") }
            });

        migrationBuilder.InsertData(
            schema: "translation",
            table: "TranslationProviderSettings",
            columns: new[] { "Name", "AllowFallback", "CircuitFailures", "CircuitSeconds", "Enabled", "Endpoint", "Languages", "MonthlyCharacterLimit", "PolicyHistoryJson", "PolicyRevision", "PricePerMillion", "Priority", "Region", "RequestsPerMinute", "RetryCount", "TimeoutSeconds", "UpdatedAtUtc", "UpdatedBy" },
            values: new object[,]
            {
                { "AI", true, 5, 30, true, "", "uk,en,es", 0L, "[]", new Guid("00000000-0000-0000-0000-000000000000"), 0m, 3, "", 0, 0, 15, null, null },
                { "Azure", true, 5, 30, true, "", "uk,en,es", 2000000L, "[]", new Guid("00000000-0000-0000-0000-000000000000"), 0m, 1, "", 0, 0, 15, null, null },
                { "Google", true, 5, 30, true, "", "uk,en,es", 450000L, "[]", new Guid("00000000-0000-0000-0000-000000000000"), 0m, 2, "", 0, 0, 15, null, null }
            });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DedupeKey",
            schema: "translation",
            table: "OutboxMessages",
            column: "DedupeKey",
            unique: true,
            filter: "[DedupeKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAtUtc",
            schema: "translation",
            table: "OutboxMessages",
            column: "ProcessedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Type_TranslationRetryAtUtc",
            schema: "translation",
            table: "OutboxMessages",
            columns: new[] { "Type", "TranslationRetryAtUtc" },
            filter: "[ProcessedAtUtc] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_PendingTranslationGenerations_ExpiresAtUtc",
            schema: "translation",
            table: "PendingTranslationGenerations",
            column: "ExpiresAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_TranslationAttempt_Provider_StartedAtUtc",
            schema: "translation",
            table: "TranslationAttempt",
            columns: new[] { "Provider", "StartedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationAttempt_Status_StartedAtUtc",
            schema: "translation",
            table: "TranslationAttempt",
            columns: new[] { "Status", "StartedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationAttempt_UserId_StartedAtUtc",
            schema: "translation",
            table: "TranslationAttempt",
            columns: new[] { "UserId", "StartedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationEntries_UserId_CreatedAtUtc",
            schema: "translation",
            table: "TranslationEntries",
            columns: new[] { "UserId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationEntries_UserId_IdentityKey",
            schema: "translation",
            table: "TranslationEntries",
            columns: new[] { "UserId", "IdentityKey" },
            unique: true,
            filter: "[IdentityKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_TranslationEntries_UserId_RequestId",
            schema: "translation",
            table: "TranslationEntries",
            columns: new[] { "UserId", "RequestId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DeletionReceipts",
            schema: "translation");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "translation");

        migrationBuilder.DropTable(
            name: "PendingTranslationGenerations",
            schema: "translation");

        migrationBuilder.DropTable(
            name: "ProcessedMessages",
            schema: "translation");

        migrationBuilder.DropTable(
            name: "TranslationAdmissionStates",
            schema: "translation");

        migrationBuilder.DropTable(
            name: "TranslationAttempt",
            schema: "translation");

        migrationBuilder.DropTable(
            name: "TranslationEntries",
            schema: "translation");

        migrationBuilder.DropTable(
            name: "TranslationProviderSettings",
            schema: "translation");
    }
}
