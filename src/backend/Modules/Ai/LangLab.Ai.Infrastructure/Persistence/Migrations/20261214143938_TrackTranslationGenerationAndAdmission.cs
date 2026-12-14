using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214143938_TrackTranslationGenerationAndAdmission : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "AdmissionRevision",
            schema: "ai",
            table: "TranslationProviderSettings",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.CreateTable(
            name: "PendingTranslationGenerations",
            schema: "ai",
            columns: table => new
            {
                Digest = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PendingTranslationGenerations", x => x.Digest);
            });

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

        migrationBuilder.CreateIndex(
            name: "IX_PendingTranslationGenerations_ExpiresAtUtc",
            schema: "ai",
            table: "PendingTranslationGenerations",
            column: "ExpiresAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PendingTranslationGenerations",
            schema: "ai");

        migrationBuilder.DropColumn(
            name: "AdmissionRevision",
            schema: "ai",
            table: "TranslationProviderSettings");
    }
}
