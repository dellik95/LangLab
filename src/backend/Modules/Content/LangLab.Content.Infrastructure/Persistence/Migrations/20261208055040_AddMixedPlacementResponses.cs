using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208055040_AddMixedPlacementResponses : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AssessmentRetries",
            schema: "content",
            table: "PlacementAttempts",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<bool>(
            name: "UsesMixedTest",
            schema: "content",
            table: "PlacementAttempts",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "ResponseText",
            schema: "content",
            table: "PlacementAnswers",
            type: "nvarchar(1200)",
            maxLength: 1200,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AssessmentRetries",
            schema: "content",
            table: "PlacementAttempts");

        migrationBuilder.DropColumn(
            name: "UsesMixedTest",
            schema: "content",
            table: "PlacementAttempts");

        migrationBuilder.DropColumn(
            name: "ResponseText",
            schema: "content",
            table: "PlacementAnswers");
    }
}
