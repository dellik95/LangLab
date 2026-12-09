using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208215442_CoverAnalyticsReportQueries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_LearningActivities_OccurredAtUtc",
            schema: "content",
            table: "LearningActivities",
            column: "OccurredAtUtc")
            .Annotation("SqlServer:Include", new[] { "TargetLanguage", "UserId", "Kind" });

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseSessions_Status_CompletedAtUtc",
            schema: "content",
            table: "ExerciseSessions",
            columns: new[] { "Status", "CompletedAtUtc" })
            .Annotation("SqlServer:Include", new[] { "TargetLanguage", "ScorePercent" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_LearningActivities_OccurredAtUtc",
            schema: "content",
            table: "LearningActivities");

        migrationBuilder.DropIndex(
            name: "IX_ExerciseSessions_Status_CompletedAtUtc",
            schema: "content",
            table: "ExerciseSessions");
    }
}
