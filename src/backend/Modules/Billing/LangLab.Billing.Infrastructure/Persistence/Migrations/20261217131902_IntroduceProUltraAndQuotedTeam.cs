using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Billing.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217131902_IntroduceProUltraAndQuotedTeam : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000002"),
            columns: new[] { "Code", "Name" },
            values: new object[] { "pro", "Pro" });

        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000003"),
            columns: new[] { "AnnualPriceCents", "DisplayOrder", "FeaturesJson", "MonthlyPriceCents" },
            values: new object[] { 0, 4, "[\"courses.all_levels\",\"practice.unlimited\",\"srs.fsrs5\",\"ai.all_tools\",\"ai.extended_quota\",\"streak.2_freezes\",\"team.reports\"]", 0 });

        migrationBuilder.InsertData(
            schema: "billing",
            table: "Plans",
            columns: new[] { "Id", "AnnualPriceCents", "Code", "Currency", "DisplayOrder", "FeaturesJson", "IsActive", "MonthlyPriceCents", "Name", "StripeAnnualPriceId", "StripeMonthlyPriceId" },
            values: new object[] { new Guid("20000000-0000-0000-0000-000000000004"), 19188, "ultra", "EUR", 3, "[\"courses.all_levels\",\"practice.unlimited\",\"srs.fsrs5\",\"ai.all_tools\",\"ai.extended_quota\",\"streak.2_freezes\"]", true, 1999, "Ultra", null, null });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000004"));

        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000002"),
            columns: new[] { "Code", "Name" },
            values: new object[] { "premium", "Premium" });

        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000003"),
            columns: new[] { "AnnualPriceCents", "DisplayOrder", "FeaturesJson", "MonthlyPriceCents" },
            values: new object[] { 19188, 3, "[\"courses.all_levels\",\"practice.unlimited\",\"srs.fsrs5\",\"ai.extended_quota\",\"team.reports\"]", 1999 });
    }
}
