using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208215442_CoverAnalyticsReportQueries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AiExecutionLogs_CreatedAtUtc_AgentKey_TargetLanguage",
            schema: "ai",
            table: "AiExecutionLogs");

        migrationBuilder.CreateIndex(
            name: "IX_AiExecutionLogs_CreatedAtUtc_AgentKey_TargetLanguage",
            schema: "ai",
            table: "AiExecutionLogs",
            columns: new[] { "CreatedAtUtc", "AgentKey", "TargetLanguage" })
            .Annotation("SqlServer:Include", new[] { "InputTokens", "OutputTokens", "DurationMs", "CostUsd" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AiExecutionLogs_CreatedAtUtc_AgentKey_TargetLanguage",
            schema: "ai",
            table: "AiExecutionLogs");

        migrationBuilder.CreateIndex(
            name: "IX_AiExecutionLogs_CreatedAtUtc_AgentKey_TargetLanguage",
            schema: "ai",
            table: "AiExecutionLogs",
            columns: new[] { "CreatedAtUtc", "AgentKey", "TargetLanguage" });
    }
}
