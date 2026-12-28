using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Community.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225125411_InitialCommunity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "community");

        migrationBuilder.CreateTable(
            name: "DeletionReceipts",
            schema: "community",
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
            name: "GroupChallenges",
            schema: "community",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Metric = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                FromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                TargetValue = table.Column<int>(type: "int", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GroupChallenges", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LeaderboardOptIns",
            schema: "community",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                IsOptedIn = table.Column<bool>(type: "bit", nullable: false),
                PublicAlias = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeaderboardOptIns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "community",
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
            schema: "community",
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
            name: "TeamCourseAssignments",
            schema: "community",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                AssignedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamCourseAssignments", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TeamInvitations",
            schema: "community",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AcceptedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RevokedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamInvitations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TeamMembers",
            schema: "community",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Role = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                JoinedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RemovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamMembers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Teams",
            schema: "community",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                SeatLimit = table.Column<int>(type: "int", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Teams", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_GroupChallenges_TeamId",
            schema: "community",
            table: "GroupChallenges",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_LeaderboardOptIns_UserId_TargetLanguage",
            schema: "community",
            table: "LeaderboardOptIns",
            columns: new[] { "UserId", "TargetLanguage" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DedupeKey",
            schema: "community",
            table: "OutboxMessages",
            column: "DedupeKey",
            unique: true,
            filter: "[DedupeKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAtUtc",
            schema: "community",
            table: "OutboxMessages",
            column: "ProcessedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_TeamCourseAssignments_TeamId_CourseId",
            schema: "community",
            table: "TeamCourseAssignments",
            columns: new[] { "TeamId", "CourseId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TeamInvitations_TeamId",
            schema: "community",
            table: "TeamInvitations",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_TeamInvitations_TokenHash",
            schema: "community",
            table: "TeamInvitations",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TeamMembers_TeamId_UserId",
            schema: "community",
            table: "TeamMembers",
            columns: new[] { "TeamId", "UserId" },
            unique: true,
            filter: "[RemovedAtUtc] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_TeamMembers_UserId",
            schema: "community",
            table: "TeamMembers",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Teams_OwnerUserId",
            schema: "community",
            table: "Teams",
            column: "OwnerUserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DeletionReceipts",
            schema: "community");

        migrationBuilder.DropTable(
            name: "GroupChallenges",
            schema: "community");

        migrationBuilder.DropTable(
            name: "LeaderboardOptIns",
            schema: "community");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "community");

        migrationBuilder.DropTable(
            name: "ProcessedMessages",
            schema: "community");

        migrationBuilder.DropTable(
            name: "TeamCourseAssignments",
            schema: "community");

        migrationBuilder.DropTable(
            name: "TeamInvitations",
            schema: "community");

        migrationBuilder.DropTable(
            name: "TeamMembers",
            schema: "community");

        migrationBuilder.DropTable(
            name: "Teams",
            schema: "community");
    }
}
