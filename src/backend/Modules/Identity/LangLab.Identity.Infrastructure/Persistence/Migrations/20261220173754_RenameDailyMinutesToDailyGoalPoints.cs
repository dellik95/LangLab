using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261220173754_RenameDailyMinutesToDailyGoalPoints : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "DailyMinutes",
            schema: "identity",
            table: "UserLanguageProfiles",
            newName: "DailyGoalPoints");

        migrationBuilder.Sql("""
            UPDATE [identity].[UserLanguageProfiles]
            SET [DailyGoalPoints] = 50
            WHERE [DailyGoalPoints] NOT IN (30, 50, 100, 150, 200);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "DailyGoalPoints",
            schema: "identity",
            table: "UserLanguageProfiles",
            newName: "DailyMinutes");
    }
}
