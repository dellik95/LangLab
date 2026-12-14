using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214195041_IndexPendingExerciseJobs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_GenerationJobs_Status_CreatedAtUtc_Id",
            schema: "ai",
            table: "GenerationJobs",
            columns: new[] { "Status", "CreatedAtUtc", "Id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_GenerationJobs_Status_CreatedAtUtc_Id",
            schema: "ai",
            table: "GenerationJobs");
    }
}
