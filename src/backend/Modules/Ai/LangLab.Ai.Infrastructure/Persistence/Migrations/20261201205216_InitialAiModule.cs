using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201205216_InitialAiModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "ai");

        migrationBuilder.CreateTable(
            name: "AgentVersions",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AgentKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Model = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                PromptVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SchemaVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SystemPromptTemplate = table.Column<string>(type: "nvarchar(max)", nullable: false),
                EnabledToolsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Temperature = table.Column<float>(type: "real", nullable: false),
                MaxOutputTokens = table.Column<int>(type: "int", nullable: false),
                TimeoutSeconds = table.Column<int>(type: "int", nullable: false),
                InputPricePer1kTokensUsd = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: false),
                OutputPricePer1kTokensUsd = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentVersions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AiExecutionLogs",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                AgentKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                AgentVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Provider = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Model = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                PromptVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InputTokens = table.Column<int>(type: "int", nullable: false),
                OutputTokens = table.Column<int>(type: "int", nullable: false),
                CostUsd = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                DurationMs = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                ErrorCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AiExecutionLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AiQuotas",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AgentKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                PeriodKey = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                MonthlyTokenLimit = table.Column<int>(type: "int", nullable: false),
                UsedTokens = table.Column<int>(type: "int", nullable: false),
                ReservedTokens = table.Column<int>(type: "int", nullable: false),
                MonthlySpendCapUsd = table.Column<decimal>(type: "decimal(10,4)", precision: 10, scale: 4, nullable: false),
                SpentUsd = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AiQuotas", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AiSafetyReports",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AgentKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Snippet = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AiSafetyReports", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RetryCount = table.Column<int>(type: "int", nullable: false),
                Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                DedupeKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ProcessedMessages",
            schema: "ai",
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
            name: "TranslationEntries",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SourceLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                SourceText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                TranslatedText = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                ExplanationJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UsageReservations",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                AgentKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Bucket = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ReservedTokens = table.Column<int>(type: "int", nullable: false),
                State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UsageReservations", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AgentVersions_AgentKey_IsActive",
            schema: "ai",
            table: "AgentVersions",
            columns: new[] { "AgentKey", "IsActive" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentVersions_AgentKey_Version",
            schema: "ai",
            table: "AgentVersions",
            columns: new[] { "AgentKey", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AiExecutionLogs_TraceId",
            schema: "ai",
            table: "AiExecutionLogs",
            column: "TraceId");

        migrationBuilder.CreateIndex(
            name: "IX_AiExecutionLogs_UserId_CreatedAtUtc",
            schema: "ai",
            table: "AiExecutionLogs",
            columns: new[] { "UserId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AiQuotas_UserId_AgentKey_PeriodKey",
            schema: "ai",
            table: "AiQuotas",
            columns: new[] { "UserId", "AgentKey", "PeriodKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AiSafetyReports_CreatedAtUtc",
            schema: "ai",
            table: "AiSafetyReports",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_AiSafetyReports_TraceId",
            schema: "ai",
            table: "AiSafetyReports",
            column: "TraceId");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DedupeKey",
            schema: "ai",
            table: "OutboxMessages",
            column: "DedupeKey",
            unique: true,
            filter: "[DedupeKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAtUtc",
            schema: "ai",
            table: "OutboxMessages",
            column: "ProcessedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_TranslationEntries_UserId_CreatedAtUtc",
            schema: "ai",
            table: "TranslationEntries",
            columns: new[] { "UserId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationEntries_UserId_RequestId",
            schema: "ai",
            table: "TranslationEntries",
            columns: new[] { "UserId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UsageReservations_UserId_AgentKey_Bucket",
            schema: "ai",
            table: "UsageReservations",
            columns: new[] { "UserId", "AgentKey", "Bucket" });

        migrationBuilder.CreateIndex(
            name: "IX_UsageReservations_UserId_RequestId",
            schema: "ai",
            table: "UsageReservations",
            columns: new[] { "UserId", "RequestId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AgentVersions",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "AiExecutionLogs",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "AiQuotas",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "AiSafetyReports",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "ProcessedMessages",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "TranslationEntries",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "UsageReservations",
            schema: "ai");
    }
}
