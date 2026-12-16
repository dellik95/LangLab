using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214140356_SeparateManualPlanGrants : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ManualPlanCode",
            schema: "identity",
            table: "Users",
            type: "nvarchar(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ManualPlanUntilUtc",
            schema: "identity",
            table: "Users",
            type: "datetimeoffset",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ManualPlanCode",
            schema: "identity",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "ManualPlanUntilUtc",
            schema: "identity",
            table: "Users");
    }
}
