using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Billing.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214192454_PersistCheckoutIntentsAndWebhookRetries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "NextReconciliationAtUtc",
            schema: "billing",
            table: "WebhookEvents",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ReconciliationAttempts",
            schema: "billing",
            table: "WebhookEvents",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<bool>(
            name: "RequiresReview",
            schema: "billing",
            table: "WebhookEvents",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "SignedObjectHash",
            schema: "billing",
            table: "WebhookEvents",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CheckoutIntents",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                KeyHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                RequestHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RetryUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AttemptUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CheckoutUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                MaskedIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                CountryCode = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                VatRatePercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                SubtotalCents = table.Column<int>(type: "int", nullable: false),
                VatAmountCents = table.Column<int>(type: "int", nullable: false),
                ReverseChargeApplied = table.Column<bool>(type: "bit", nullable: false),
                Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CheckoutIntents", x => x.Id);
                table.ForeignKey(
                    name: "FK_CheckoutIntents_Subscriptions_Id",
                    column: x => x.Id,
                    principalSchema: "billing",
                    principalTable: "Subscriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WebhookEvents_Provider_NextReconciliationAtUtc_Id",
            schema: "billing",
            table: "WebhookEvents",
            columns: new[] { "Provider", "NextReconciliationAtUtc", "Id" },
            filter: "[Status] = N'PendingReconciliation' AND [RequiresReview] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_CheckoutIntents_RetryUntilUtc",
            schema: "billing",
            table: "CheckoutIntents",
            column: "RetryUntilUtc");

        migrationBuilder.CreateIndex(
            name: "IX_CheckoutIntents_UserId_KeyHash",
            schema: "billing",
            table: "CheckoutIntents",
            columns: new[] { "UserId", "KeyHash" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [billing].[CheckoutIntents])
                OR EXISTS (SELECT 1 FROM [billing].[WebhookEvents]
                           WHERE [Status] = N'PendingReconciliation'
                              AND ([ReconciliationAttempts] > 0 OR [SignedObjectHash] IS NOT NULL OR [RequiresReview] = 1))
                THROW 51007, 'Preserve checkout idempotency and reconciliation history before reverting Billing.', 1;
            """);

        migrationBuilder.DropTable(
            name: "CheckoutIntents",
            schema: "billing");

        migrationBuilder.DropIndex(
            name: "IX_WebhookEvents_Provider_NextReconciliationAtUtc_Id",
            schema: "billing",
            table: "WebhookEvents");

        migrationBuilder.DropColumn(
            name: "NextReconciliationAtUtc",
            schema: "billing",
            table: "WebhookEvents");

        migrationBuilder.DropColumn(
            name: "ReconciliationAttempts",
            schema: "billing",
            table: "WebhookEvents");

        migrationBuilder.DropColumn(
            name: "RequiresReview",
            schema: "billing",
            table: "WebhookEvents");

        migrationBuilder.DropColumn(
            name: "SignedObjectHash",
            schema: "billing",
            table: "WebhookEvents");
    }
}
