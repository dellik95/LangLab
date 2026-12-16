using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Billing.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214140237_TrackRefundTotalsAndSubscriptionDeadlines : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "CancellationAttempts",
            schema: "billing",
            table: "Subscriptions",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Guid>(
            name: "CancellationRequestId",
            schema: "billing",
            table: "Subscriptions",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "GraceExpiredAtUtc",
            schema: "billing",
            table: "Subscriptions",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "NextCancellationAttemptUtc",
            schema: "billing",
            table: "Subscriptions",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "RefundedCents",
            schema: "billing",
            table: "Invoices",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.Sql("""
            UPDATE [billing].[Invoices] SET [RefundedCents] = [TotalCents]
            WHERE [Kind] = N'Invoice' AND [Status] = N'Refunded';
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Subscriptions_NextCancellationAttemptUtc",
            schema: "billing",
            table: "Subscriptions",
            column: "NextCancellationAttemptUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Subscriptions_Status_GracePeriodEndUtc",
            schema: "billing",
            table: "Subscriptions",
            columns: new[] { "Status", "GracePeriodEndUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [billing].[Invoices] WHERE [RefundedCents] > 0 AND [RefundedCents] < [TotalCents])
               OR EXISTS (SELECT 1 FROM [billing].[Subscriptions] WHERE [CancellationRequestId] IS NOT NULL AND [Status] <> N'Canceled')
            THROW 51005, 'Reconcile partial refunds and pending cancellations before rollback.', 1;
            """);
        migrationBuilder.DropIndex(
            name: "IX_Subscriptions_NextCancellationAttemptUtc",
            schema: "billing",
            table: "Subscriptions");

        migrationBuilder.DropIndex(
            name: "IX_Subscriptions_Status_GracePeriodEndUtc",
            schema: "billing",
            table: "Subscriptions");

        migrationBuilder.DropColumn(
            name: "CancellationAttempts",
            schema: "billing",
            table: "Subscriptions");

        migrationBuilder.DropColumn(
            name: "CancellationRequestId",
            schema: "billing",
            table: "Subscriptions");

        migrationBuilder.DropColumn(
            name: "GraceExpiredAtUtc",
            schema: "billing",
            table: "Subscriptions");

        migrationBuilder.DropColumn(
            name: "NextCancellationAttemptUtc",
            schema: "billing",
            table: "Subscriptions");

        migrationBuilder.DropColumn(
            name: "RefundedCents",
            schema: "billing",
            table: "Invoices");
    }
}
