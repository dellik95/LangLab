using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223101338_RemoveLegacyAdmissionRevision : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AdmissionRevision",
            schema: "ai",
            table: "TranslationProviderSettings");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "AdmissionRevision",
            schema: "ai",
            table: "TranslationProviderSettings",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.UpdateData(
            schema: "ai",
            table: "TranslationProviderSettings",
            keyColumn: "Name",
            keyValue: "AI",
            column: "AdmissionRevision",
            value: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.UpdateData(
            schema: "ai",
            table: "TranslationProviderSettings",
            keyColumn: "Name",
            keyValue: "Azure",
            column: "AdmissionRevision",
            value: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.UpdateData(
            schema: "ai",
            table: "TranslationProviderSettings",
            keyColumn: "Name",
            keyValue: "Google",
            column: "AdmissionRevision",
            value: new Guid("00000000-0000-0000-0000-000000000000"));
    }
}
