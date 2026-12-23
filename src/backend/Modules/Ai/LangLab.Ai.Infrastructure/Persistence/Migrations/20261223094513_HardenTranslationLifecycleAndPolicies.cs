using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223094513_HardenTranslationLifecycleAndPolicies : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PolicyHistoryJson",
            schema: "ai",
            table: "TranslationProviderSettings",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<Guid>(
            name: "PolicyRevision",
            schema: "ai",
            table: "TranslationProviderSettings",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "UpdatedAtUtc",
            schema: "ai",
            table: "TranslationProviderSettings",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "UpdatedBy",
            schema: "ai",
            table: "TranslationProviderSettings",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "QualityStatus",
            schema: "ai",
            table: "TranslationEntries",
            type: "varchar(24)",
            unicode: false,
            maxLength: 24,
            nullable: false,
            defaultValue: "verified");

        migrationBuilder.AlterColumn<string>(
            name: "Status",
            schema: "ai",
            table: "TranslationAttempt",
            type: "varchar(32)",
            unicode: false,
            maxLength: 32,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(max)");

        migrationBuilder.AddColumn<int>(
            name: "BatchItemIndex",
            schema: "ai",
            table: "TranslationAttempt",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CommandRequestId",
            schema: "ai",
            table: "TranslationAttempt",
            type: "varchar(128)",
            unicode: false,
            maxLength: 128,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "Currency",
            schema: "ai",
            table: "TranslationAttempt",
            type: "varchar(8)",
            unicode: false,
            maxLength: 8,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DispatchedAtUtc",
            schema: "ai",
            table: "TranslationAttempt",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "FinalizedAtUtc",
            schema: "ai",
            table: "TranslationAttempt",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Operation",
            schema: "ai",
            table: "TranslationAttempt",
            type: "varchar(32)",
            unicode: false,
            maxLength: 32,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<decimal>(
            name: "PricePerMillionSnapshot",
            schema: "ai",
            table: "TranslationAttempt",
            type: "decimal(12,4)",
            precision: 12,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "Region",
            schema: "ai",
            table: "TranslationAttempt",
            type: "varchar(40)",
            unicode: false,
            maxLength: 40,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "UnitType",
            schema: "ai",
            table: "TranslationAttempt",
            type: "varchar(24)",
            unicode: false,
            maxLength: 24,
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "TranslationAdmissionStates",
            schema: "ai",
            columns: table => new
            {
                Name = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                Revision = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LastProbeAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TranslationAdmissionStates", x => x.Name);
            });

        migrationBuilder.InsertData(
            schema: "ai",
            table: "TranslationAdmissionStates",
            columns: new[] { "Name", "LastProbeAtUtc", "Revision" },
            values: new object[,]
            {
                { "Azure", null, new Guid("00000000-0000-0000-0000-000000000000") },
                { "Google", null, new Guid("00000000-0000-0000-0000-000000000000") }
            });

        migrationBuilder.UpdateData(
            schema: "ai",
            table: "TranslationProviderSettings",
            keyColumn: "Name",
            keyValue: "AI",
            columns: new[] { "PolicyHistoryJson", "PolicyRevision", "UpdatedAtUtc", "UpdatedBy" },
            values: new object[] { "[]", new Guid("00000000-0000-0000-0000-000000000000"), null, null });

        migrationBuilder.UpdateData(
            schema: "ai",
            table: "TranslationProviderSettings",
            keyColumn: "Name",
            keyValue: "Azure",
            columns: new[] { "PolicyHistoryJson", "PolicyRevision", "UpdatedAtUtc", "UpdatedBy" },
            values: new object[] { "[]", new Guid("00000000-0000-0000-0000-000000000000"), null, null });

        migrationBuilder.UpdateData(
            schema: "ai",
            table: "TranslationProviderSettings",
            keyColumn: "Name",
            keyValue: "Google",
            columns: new[] { "PolicyHistoryJson", "PolicyRevision", "UpdatedAtUtc", "UpdatedBy" },
            values: new object[] { "[]", new Guid("00000000-0000-0000-0000-000000000000"), null, null });

        migrationBuilder.CreateIndex(
            name: "IX_TranslationAttempt_Status_StartedAtUtc",
            schema: "ai",
            table: "TranslationAttempt",
            columns: new[] { "Status", "StartedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TranslationAdmissionStates",
            schema: "ai");

        migrationBuilder.DropIndex(
            name: "IX_TranslationAttempt_Status_StartedAtUtc",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "PolicyHistoryJson",
            schema: "ai",
            table: "TranslationProviderSettings");

        migrationBuilder.DropColumn(
            name: "PolicyRevision",
            schema: "ai",
            table: "TranslationProviderSettings");

        migrationBuilder.DropColumn(
            name: "UpdatedAtUtc",
            schema: "ai",
            table: "TranslationProviderSettings");

        migrationBuilder.DropColumn(
            name: "UpdatedBy",
            schema: "ai",
            table: "TranslationProviderSettings");

        migrationBuilder.DropColumn(
            name: "QualityStatus",
            schema: "ai",
            table: "TranslationEntries");

        migrationBuilder.DropColumn(
            name: "BatchItemIndex",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "CommandRequestId",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "Currency",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "DispatchedAtUtc",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "FinalizedAtUtc",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "Operation",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "PricePerMillionSnapshot",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "Region",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.DropColumn(
            name: "UnitType",
            schema: "ai",
            table: "TranslationAttempt");

        migrationBuilder.AlterColumn<string>(
            name: "Status",
            schema: "ai",
            table: "TranslationAttempt",
            type: "nvarchar(max)",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(32)",
            oldUnicode: false,
            oldMaxLength: 32);
    }
}
