using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214135641_ClaimOutboxEmailAndTrackRetries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO [identity].[FeatureFlags]
                ([Key], [Scope], [Enabled], [Description], [Version], [UpdatedAtUtc])
            SELECT defaults.[Key], 'Global', defaults.Enabled, defaults.[Description], 1, SYSUTCDATETIME()
            FROM (VALUES
                ('oidc.google.enabled', 1, 'Enable Google OIDC'),
                ('oidc.microsoft.enabled', 1, 'Enable Microsoft OIDC'),
                ('oidc.apple.enabled', 0, 'Enable Apple OIDC')
            ) AS defaults([Key], Enabled, [Description])
            WHERE NOT EXISTS (SELECT 1 FROM [identity].[FeatureFlags] f WHERE f.[Key] = defaults.[Key]);
            """);

        migrationBuilder.AddColumn<bool>(
            name: "EmailDispatchStarted",
            schema: "identity",
            table: "OutboxMessages",
            type: "bit",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EmailLeaseId",
            schema: "identity",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "EmailLeaseUntilUtc",
            schema: "identity",
            table: "OutboxMessages",
            type: "datetimeoffset",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EmailDispatchStarted",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EmailLeaseId",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EmailLeaseUntilUtc",
            schema: "identity",
            table: "OutboxMessages");
    }
}
