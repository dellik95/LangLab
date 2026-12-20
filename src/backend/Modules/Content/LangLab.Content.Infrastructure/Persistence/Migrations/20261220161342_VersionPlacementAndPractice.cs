using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261220161342_VersionPlacementAndPractice : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "UsesMixedTest",
            schema: "content",
            table: "PlacementAttempts",
            newName: "UsedAiEvaluation");

        migrationBuilder.AddColumn<int>(
            name: "BankVersion",
            schema: "content",
            table: "PlacementAttempts",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<byte[]>(
            name: "RowVersion",
            schema: "content",
            table: "ExerciseSessions",
            type: "rowversion",
            rowVersion: true,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BankVersion",
            schema: "content",
            table: "PlacementAttempts");

        migrationBuilder.DropColumn(
            name: "RowVersion",
            schema: "content",
            table: "ExerciseSessions");

        migrationBuilder.RenameColumn(
            name: "UsedAiEvaluation",
            schema: "content",
            table: "PlacementAttempts",
            newName: "UsesMixedTest");
    }
}
