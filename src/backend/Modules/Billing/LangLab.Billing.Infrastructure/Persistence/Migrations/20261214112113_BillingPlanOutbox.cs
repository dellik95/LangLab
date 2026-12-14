using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Billing.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214112113_BillingPlanOutbox : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "NextAttemptUtc",
            schema: "billing",
            table: "OutboxMessages",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "RequiresReview",
            schema: "billing",
            table: "OutboxMessages",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "PlanStates",
            schema: "billing",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Revision = table.Column<long>(type: "bigint", nullable: false),
                LatestMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlanStates", x => x.UserId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WebhookEvents_ProcessedAtUtc_Id",
            schema: "billing",
            table: "WebhookEvents",
            columns: new[] { "ProcessedAtUtc", "Id" },
            filter: "[Status] = N'PendingPlanSync' AND [PendingPlanSubscriptionId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Type_NextAttemptUtc_OccurredAtUtc",
            schema: "billing",
            table: "OutboxMessages",
            columns: new[] { "Type", "NextAttemptUtc", "OccurredAtUtc" },
            filter: "[ProcessedAtUtc] IS NULL AND [RequiresReview] = 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [billing].[PlanStates])
               OR EXISTS (SELECT 1 FROM [billing].[OutboxMessages] WHERE [Type] = N'billing.plan-changed.v1')
                THROW 51003, 'Preserve billing plan revisions and deliveries. Roll back the application only.', 1;
            """);

        migrationBuilder.DropTable(
            name: "PlanStates",
            schema: "billing");

        migrationBuilder.DropIndex(
            name: "IX_WebhookEvents_ProcessedAtUtc_Id",
            schema: "billing",
            table: "WebhookEvents");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_Type_NextAttemptUtc_OccurredAtUtc",
            schema: "billing",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "NextAttemptUtc",
            schema: "billing",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "RequiresReview",
            schema: "billing",
            table: "OutboxMessages");
    }
}
