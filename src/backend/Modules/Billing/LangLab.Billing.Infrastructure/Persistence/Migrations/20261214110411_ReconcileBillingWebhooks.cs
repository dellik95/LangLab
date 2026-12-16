using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Billing.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214110411_ReconcileBillingWebhooks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (
                SELECT 1 FROM [billing].[Subscriptions]
                GROUP BY [Provider], [ExternalSubscriptionId] HAVING COUNT(*) > 1
            ) OR EXISTS (
                SELECT 1 FROM [billing].[Subscriptions] WHERE [CheckoutSessionId] IS NOT NULL
                GROUP BY [Provider], [CheckoutSessionId] HAVING COUNT(*) > 1
            )
                THROW 51001, 'Reconcile duplicate billing subscription or checkout references before upgrading.', 1;
            """);

        migrationBuilder.DropIndex(
            name: "IX_Subscriptions_CheckoutSessionId",
            schema: "billing",
            table: "Subscriptions");

        migrationBuilder.AddColumn<Guid>(
            name: "PendingPlanSubscriptionId",
            schema: "billing",
            table: "WebhookEvents",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Subscriptions_Provider_CheckoutSessionId",
            schema: "billing",
            table: "Subscriptions",
            columns: new[] { "Provider", "CheckoutSessionId" },
            unique: true,
            filter: "[CheckoutSessionId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Subscriptions_Provider_ExternalSubscriptionId",
            schema: "billing",
            table: "Subscriptions",
            columns: new[] { "Provider", "ExternalSubscriptionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_ExternalPaymentId",
            schema: "billing",
            table: "Invoices",
            column: "ExternalPaymentId",
            filter: "[ExternalPaymentId] IS NOT NULL AND [Kind] = N'Invoice'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [billing].[WebhookEvents] WHERE [Status] IN (N'PendingPlanSync', N'PendingReconciliation'))
                THROW 51002, 'Resolve pending billing events before downgrading.', 1;
            """);

        migrationBuilder.DropIndex(
            name: "IX_Subscriptions_Provider_CheckoutSessionId",
            schema: "billing",
            table: "Subscriptions");

        migrationBuilder.DropIndex(
            name: "IX_Subscriptions_Provider_ExternalSubscriptionId",
            schema: "billing",
            table: "Subscriptions");

        migrationBuilder.DropIndex(
            name: "IX_Invoices_ExternalPaymentId",
            schema: "billing",
            table: "Invoices");

        migrationBuilder.DropColumn(
            name: "PendingPlanSubscriptionId",
            schema: "billing",
            table: "WebhookEvents");

        migrationBuilder.CreateIndex(
            name: "IX_Subscriptions_CheckoutSessionId",
            schema: "billing",
            table: "Subscriptions",
            column: "CheckoutSessionId");
    }
}
