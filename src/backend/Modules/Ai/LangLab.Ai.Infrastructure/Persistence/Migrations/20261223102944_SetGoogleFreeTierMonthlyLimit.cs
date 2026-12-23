using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223102944_SetGoogleFreeTierMonthlyLimit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            schema: "ai",
            table: "TranslationProviderSettings",
            keyColumn: "Name",
            keyValue: "Google",
            column: "MonthlyCharacterLimit",
            value: 450000L);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            schema: "ai",
            table: "TranslationProviderSettings",
            keyColumn: "Name",
            keyValue: "Google",
            column: "MonthlyCharacterLimit",
            value: 0L);
    }
}
