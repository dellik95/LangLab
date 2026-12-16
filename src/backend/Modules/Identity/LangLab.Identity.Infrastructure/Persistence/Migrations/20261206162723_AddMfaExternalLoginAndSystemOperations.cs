using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206162723_AddMfaExternalLoginAndSystemOperations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ExternalLogins",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Issuer = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Subject = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                LinkedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExternalLogins", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FeatureFlags",
            schema: "identity",
            columns: table => new
            {
                Key = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Scope = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                Enabled = table.Column<bool>(type: "bit", nullable: false),
                Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FeatureFlags", x => x.Key);
            });

        migrationBuilder.CreateTable(
            name: "MfaCredentials",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SecretBase32 = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                EnabledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MfaCredentials", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MfaLoginChallenges",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ChallengeTokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                RememberMe = table.Column<bool>(type: "bit", nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ConsumedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MfaLoginChallenges", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MfaRecoveryCodes",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CodeHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                UsedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MfaRecoveryCodes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OidcAuthStates",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                State = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Nonce = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                FlowKind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InitiatingUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ConsumedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OidcAuthStates", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SystemJobRuns",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                JobType = table.Column<string>(type: "nvarchar(96)", maxLength: 96, nullable: false),
                BusinessKey = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                Queue = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Attempt = table.Column<int>(type: "int", nullable: false),
                ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SystemJobRuns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SystemSettings",
            schema: "identity",
            columns: table => new
            {
                Key = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Category = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                TypedValue = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                IsSecret = table.Column<bool>(type: "bit", nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SystemSettings", x => x.Key);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ExternalLogins_Issuer_Subject",
            schema: "identity",
            table: "ExternalLogins",
            columns: new[] { "Issuer", "Subject" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExternalLogins_UserId",
            schema: "identity",
            table: "ExternalLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_MfaCredentials_UserId",
            schema: "identity",
            table: "MfaCredentials",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MfaLoginChallenges_ChallengeTokenHash",
            schema: "identity",
            table: "MfaLoginChallenges",
            column: "ChallengeTokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MfaRecoveryCodes_UserId_CodeHash",
            schema: "identity",
            table: "MfaRecoveryCodes",
            columns: new[] { "UserId", "CodeHash" });

        migrationBuilder.CreateIndex(
            name: "IX_OidcAuthStates_State",
            schema: "identity",
            table: "OidcAuthStates",
            column: "State",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SystemJobRuns_BusinessKey",
            schema: "identity",
            table: "SystemJobRuns",
            column: "BusinessKey");

        migrationBuilder.CreateIndex(
            name: "IX_SystemJobRuns_StartedAtUtc",
            schema: "identity",
            table: "SystemJobRuns",
            column: "StartedAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ExternalLogins",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "FeatureFlags",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "MfaCredentials",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "MfaLoginChallenges",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "MfaRecoveryCodes",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "OidcAuthStates",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "SystemJobRuns",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "SystemSettings",
            schema: "identity");
    }
}
