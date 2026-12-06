using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206145216_AddWave9RemindersAndPushSubscriptions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PushSubscriptions",
            schema: "identity",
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
            schema: "identity",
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
            schema: "identity",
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
            name: "IX_PushSubscriptions_UserId",
            schema: "identity",
            table: "PushSubscriptions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReminderDeliveries_UserId_ReminderType_TargetLanguage_LocalDate",
            schema: "identity",
            table: "ReminderDeliveries",
            columns: new[] { "UserId", "ReminderType", "TargetLanguage", "LocalDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReminderPreferences_UnsubscribeToken",
            schema: "identity",
            table: "ReminderPreferences",
            column: "UnsubscribeToken",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReminderPreferences_UserId",
            schema: "identity",
            table: "ReminderPreferences",
            column: "UserId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PushSubscriptions",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "ReminderDeliveries",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "ReminderPreferences",
            schema: "identity");
    }
}
