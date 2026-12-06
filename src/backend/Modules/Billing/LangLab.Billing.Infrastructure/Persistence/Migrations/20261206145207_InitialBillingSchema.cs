using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LangLab.Billing.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206145207_InitialBillingSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "billing");

        migrationBuilder.CreateSequence(
            name: "InvoiceNumberSeq",
            schema: "billing");

        migrationBuilder.CreateTable(
            name: "Customers",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ExternalCustomerId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CountryCode = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                VatNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                BillingName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                BillingEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                IsAnonymized = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Customers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Invoices",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InvoiceNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                RelatedInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PlanCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                SubtotalCents = table.Column<int>(type: "int", nullable: false),
                VatRatePercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                VatAmountCents = table.Column<int>(type: "int", nullable: false),
                TotalCents = table.Column<int>(type: "int", nullable: false),
                CountryCode = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                CustomerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                CustomerEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                CustomerVatNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                IsPiiAnonymized = table.Column<bool>(type: "bit", nullable: false),
                ExternalPaymentId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invoices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "billing",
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
            name: "Plans",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                MonthlyPriceCents = table.Column<int>(type: "int", nullable: false),
                AnnualPriceCents = table.Column<int>(type: "int", nullable: false),
                StripeMonthlyPriceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                StripeAnnualPriceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                FeaturesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                DisplayOrder = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Plans", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ProcessedMessages",
            schema: "billing",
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
            name: "Subscriptions",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PlanCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                BillingCycle = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ExternalSubscriptionId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CheckoutSessionId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                CurrentPeriodStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CurrentPeriodEndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                GracePeriodEndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CancelAtPeriodEnd = table.Column<bool>(type: "bit", nullable: false),
                CanceledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Subscriptions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WebhookEvents",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ExternalEventId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                EventType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                PayloadHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WebhookEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WithdrawalConsents",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CheckoutSessionId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CountryCode = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                VatRatePercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                WaiverAccepted = table.Column<bool>(type: "bit", nullable: false),
                WaiverTextVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                MaskedIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                AcceptedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WithdrawalConsents", x => x.Id);
            });

        migrationBuilder.InsertData(
            schema: "billing",
            table: "Plans",
            columns: new[] { "Id", "AnnualPriceCents", "Code", "Currency", "DisplayOrder", "FeaturesJson", "IsActive", "MonthlyPriceCents", "Name", "StripeAnnualPriceId", "StripeMonthlyPriceId" },
            values: new object[,]
            {
                { new Guid("20000000-0000-0000-0000-000000000001"), 0, "free", "EUR", 1, "[\"courses.a1_a2\",\"practice.basic\",\"vocab.basic\",\"streak.1_freeze\"]", true, 0, "Free", null, null },
                { new Guid("20000000-0000-0000-0000-000000000002"), 9588, "premium", "EUR", 2, "[\"courses.all_levels\",\"practice.unlimited\",\"srs.fsrs5\",\"ai.all_tools\",\"streak.2_freezes\"]", true, 999, "Premium", null, null },
                { new Guid("20000000-0000-0000-0000-000000000003"), 19188, "team", "EUR", 3, "[\"courses.all_levels\",\"practice.unlimited\",\"srs.fsrs5\",\"ai.extended_quota\",\"team.reports\"]", true, 1999, "Team", null, null }
            });

        migrationBuilder.CreateIndex(
            name: "IX_Customers_UserId",
            schema: "billing",
            table: "Customers",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_InvoiceNumber",
            schema: "billing",
            table: "Invoices",
            column: "InvoiceNumber",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_UserId_IssuedAtUtc",
            schema: "billing",
            table: "Invoices",
            columns: new[] { "UserId", "IssuedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DedupeKey",
            schema: "billing",
            table: "OutboxMessages",
            column: "DedupeKey",
            unique: true,
            filter: "[DedupeKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAtUtc",
            schema: "billing",
            table: "OutboxMessages",
            column: "ProcessedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Plans_Code",
            schema: "billing",
            table: "Plans",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Subscriptions_CheckoutSessionId",
            schema: "billing",
            table: "Subscriptions",
            column: "CheckoutSessionId");

        migrationBuilder.CreateIndex(
            name: "IX_Subscriptions_UserId_CreatedAtUtc",
            schema: "billing",
            table: "Subscriptions",
            columns: new[] { "UserId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_WebhookEvents_Provider_ExternalEventId",
            schema: "billing",
            table: "WebhookEvents",
            columns: new[] { "Provider", "ExternalEventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WithdrawalConsents_UserId_AcceptedAtUtc",
            schema: "billing",
            table: "WithdrawalConsents",
            columns: new[] { "UserId", "AcceptedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Customers",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "Invoices",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "Plans",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "ProcessedMessages",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "Subscriptions",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "WebhookEvents",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "WithdrawalConsents",
            schema: "billing");

        migrationBuilder.DropSequence(
            name: "InvoiceNumberSeq",
            schema: "billing");
    }
}
