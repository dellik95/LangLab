using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Notifications.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225130111_InitialNotifications : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "notifications");

        migrationBuilder.CreateTable(
            name: "DeletionReceipts",
            schema: "notifications",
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
            schema: "notifications",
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
                EmailDispatchStarted = table.Column<bool>(type: "bit", nullable: true),
                EmailLeaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                EmailLeaseUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ProcessedMessages",
            schema: "notifications",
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
            name: "PushSubscriptions",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Endpoint = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                P256dh = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Auth = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                UserAgent = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PushSubscriptions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ReminderDeliveries",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ReminderType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LocalDate = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Channel = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                SentAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReminderDeliveries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ReminderPreferences",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EmailEnabled = table.Column<bool>(type: "bit", nullable: false),
                PushEnabled = table.Column<bool>(type: "bit", nullable: false),
                PreferredLocalTime = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Timezone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DaysOfWeekCsv = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                StreakRiskEnabled = table.Column<bool>(type: "bit", nullable: false),
                SrsDueEnabled = table.Column<bool>(type: "bit", nullable: false),
                QuietHoursStart = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                QuietHoursEnd = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                UnsubscribeToken = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReminderPreferences", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DedupeKey",
            schema: "notifications",
            table: "OutboxMessages",
            column: "DedupeKey",
            unique: true,
            filter: "[DedupeKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAtUtc",
            schema: "notifications",
            table: "OutboxMessages",
            column: "ProcessedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_PushSubscriptions_UserId",
            schema: "notifications",
            table: "PushSubscriptions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReminderDeliveries_UserId_ReminderType_TargetLanguage_LocalDate",
            schema: "notifications",
            table: "ReminderDeliveries",
            columns: new[] { "UserId", "ReminderType", "TargetLanguage", "LocalDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReminderPreferences_UnsubscribeToken",
            schema: "notifications",
            table: "ReminderPreferences",
            column: "UnsubscribeToken",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReminderPreferences_UserId",
            schema: "notifications",
            table: "ReminderPreferences",
            column: "UserId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DeletionReceipts",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "ProcessedMessages",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "PushSubscriptions",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "ReminderDeliveries",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "ReminderPreferences",
            schema: "notifications");
    }
}
