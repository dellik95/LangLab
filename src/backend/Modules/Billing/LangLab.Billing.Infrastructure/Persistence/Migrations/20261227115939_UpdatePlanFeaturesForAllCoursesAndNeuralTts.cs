using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Billing.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261227115939_UpdatePlanFeaturesForAllCoursesAndNeuralTts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000001"),
            column: "FeaturesJson",
            value: "[\"courses.all_levels\",\"practice.unlimited\",\"vocab.tap_translate\",\"srs.fsrs5\",\"streak.1_freeze\"]");

        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000002"),
            column: "FeaturesJson",
            value: "[\"courses.all_levels\",\"practice.unlimited\",\"vocab.tap_translate\",\"srs.fsrs5\",\"speech.neural_tts\",\"ai.all_tools\",\"analytics.advanced\",\"mobile.offline\",\"streak.2_freezes\"]");

        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000003"),
            column: "FeaturesJson",
            value: "[\"courses.all_levels\",\"practice.unlimited\",\"vocab.tap_translate\",\"srs.fsrs5\",\"speech.neural_tts\",\"ai.all_tools\",\"ai.extended_quota\",\"analytics.advanced\",\"mobile.offline\",\"streak.2_freezes\",\"team.reports\"]");

        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000004"),
            column: "FeaturesJson",
            value: "[\"courses.all_levels\",\"practice.unlimited\",\"vocab.tap_translate\",\"srs.fsrs5\",\"speech.neural_tts\",\"ai.all_tools\",\"ai.extended_quota\",\"analytics.advanced\",\"mobile.offline\",\"streak.2_freezes\"]");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000001"),
            column: "FeaturesJson",
            value: "[\"courses.a1_a2\",\"practice.basic\",\"vocab.basic\",\"streak.1_freeze\"]");

        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000002"),
            column: "FeaturesJson",
            value: "[\"courses.all_levels\",\"practice.unlimited\",\"srs.fsrs5\",\"ai.all_tools\",\"streak.2_freezes\"]");

        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000003"),
            column: "FeaturesJson",
            value: "[\"courses.all_levels\",\"practice.unlimited\",\"srs.fsrs5\",\"ai.all_tools\",\"ai.extended_quota\",\"streak.2_freezes\",\"team.reports\"]");

        migrationBuilder.UpdateData(
            schema: "billing",
            table: "Plans",
            keyColumn: "Id",
            keyValue: new Guid("20000000-0000-0000-0000-000000000004"),
            column: "FeaturesJson",
            value: "[\"courses.all_levels\",\"practice.unlimited\",\"srs.fsrs5\",\"ai.all_tools\",\"ai.extended_quota\",\"streak.2_freezes\"]");
    }
}
