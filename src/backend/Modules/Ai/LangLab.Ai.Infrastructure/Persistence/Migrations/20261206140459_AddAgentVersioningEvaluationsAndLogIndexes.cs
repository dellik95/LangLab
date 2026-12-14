using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206140459_AddAgentVersioningEvaluationsAndLogIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ResolutionNote",
            schema: "ai",
            table: "AiSafetyReports",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ReviewedAtUtc",
            schema: "ai",
            table: "AiSafetyReports",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ReviewedBy",
            schema: "ai",
            table: "AiSafetyReports",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "EvalPassRate",
            schema: "ai",
            table: "AgentVersions",
            type: "float",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "EvalPassedAtUtc",
            schema: "ai",
            table: "AgentVersions",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "EvalStatus",
            schema: "ai",
            table: "AgentVersions",
            type: "nvarchar(24)",
            maxLength: 24,
            nullable: false,
            defaultValue: "Passed");

        migrationBuilder.AddColumn<string>(
            name: "EvalSummaryJson",
            schema: "ai",
            table: "AgentVersions",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsEnabled",
            schema: "ai",
            table: "AgentVersions",
            type: "bit",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<string>(
            name: "LanguageOverridesJson",
            schema: "ai",
            table: "AgentVersions",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "{}");

        migrationBuilder.AddColumn<string>(
            name: "Notes",
            schema: "ai",
            table: "AgentVersions",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "PublishedAtUtc",
            schema: "ai",
            table: "AgentVersions",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "PublishedBy",
            schema: "ai",
            table: "AgentVersions",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Status",
            schema: "ai",
            table: "AgentVersions",
            type: "nvarchar(24)",
            maxLength: 24,
            nullable: false,
            defaultValue: "Published");

        migrationBuilder.CreateTable(
            name: "AgentEvalRuns",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AgentVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AgentKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                TotalCases = table.Column<int>(type: "int", nullable: false),
                PassedCases = table.Column<int>(type: "int", nullable: false),
                PassRate = table.Column<double>(type: "float", nullable: false),
                Threshold = table.Column<double>(type: "float", nullable: false),
                Passed = table.Column<bool>(type: "bit", nullable: false),
                DetailsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ExecutedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ExecutedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentEvalRuns", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentEvalRuns_AgentVersions_AgentVersionId",
                    column: x => x.AgentVersionId,
                    principalSchema: "ai",
                    principalTable: "AgentVersions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AiExecutionLogs_CreatedAtUtc_AgentKey_TargetLanguage",
            schema: "ai",
            table: "AiExecutionLogs",
            columns: new[] { "CreatedAtUtc", "AgentKey", "TargetLanguage" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentVersions_AgentKey_Status",
            schema: "ai",
            table: "AgentVersions",
            columns: new[] { "AgentKey", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentEvalRuns_AgentKey_ExecutedAtUtc",
            schema: "ai",
            table: "AgentEvalRuns",
            columns: new[] { "AgentKey", "ExecutedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentEvalRuns_AgentVersionId_ExecutedAtUtc",
            schema: "ai",
            table: "AgentEvalRuns",
            columns: new[] { "AgentVersionId", "ExecutedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AgentEvalRuns",
            schema: "ai");

        migrationBuilder.DropIndex(
            name: "IX_AiExecutionLogs_CreatedAtUtc_AgentKey_TargetLanguage",
            schema: "ai",
            table: "AiExecutionLogs");

        migrationBuilder.DropIndex(
            name: "IX_AgentVersions_AgentKey_Status",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "ResolutionNote",
            schema: "ai",
            table: "AiSafetyReports");

        migrationBuilder.DropColumn(
            name: "ReviewedAtUtc",
            schema: "ai",
            table: "AiSafetyReports");

        migrationBuilder.DropColumn(
            name: "ReviewedBy",
            schema: "ai",
            table: "AiSafetyReports");

        migrationBuilder.DropColumn(
            name: "EvalPassRate",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "EvalPassedAtUtc",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "EvalStatus",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "EvalSummaryJson",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "IsEnabled",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "LanguageOverridesJson",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "Notes",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "PublishedAtUtc",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "PublishedBy",
            schema: "ai",
            table: "AgentVersions");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "ai",
            table: "AgentVersions");
    }
}
