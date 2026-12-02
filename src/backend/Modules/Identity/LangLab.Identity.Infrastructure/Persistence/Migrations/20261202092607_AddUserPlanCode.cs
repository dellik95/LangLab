using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202092607_AddUserPlanCode : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PlanCode",
            schema: "identity",
            table: "Users",
            type: "nvarchar(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "free");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PlanCode",
            schema: "identity",
            table: "Users");
    }
}
