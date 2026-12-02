using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202101407_AddAiStudyPlans : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StudyPlans",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                DailyMinutesBudget = table.Column<int>(type: "int", nullable: false),
                FromDate = table.Column<DateOnly>(type: "date", nullable: false),
                ToDate = table.Column<DateOnly>(type: "date", nullable: false),
                State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Rationale = table.Column<string>(type: "nvarchar(max)", nullable: false),
                SourceSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                PromptVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Model = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                TraceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AcceptedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StudyPlans", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "StudyPlanItems",
            schema: "ai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StudyPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ScheduledDate = table.Column<DateOnly>(type: "date", nullable: false),
                DayIndex = table.Column<int>(type: "int", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                ActivityType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                ContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RoutePath = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Minutes = table.Column<int>(type: "int", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                IsCompleted = table.Column<bool>(type: "bit", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StudyPlanItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_StudyPlanItems_StudyPlans_StudyPlanId",
                    column: x => x.StudyPlanId,
                    principalSchema: "ai",
                    principalTable: "StudyPlans",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StudyPlanItems_StudyPlanId_DayIndex_Position",
            schema: "ai",
            table: "StudyPlanItems",
            columns: new[] { "StudyPlanId", "DayIndex", "Position" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StudyPlans_OwnerUserId_TargetLanguage_State",
            schema: "ai",
            table: "StudyPlans",
            columns: new[] { "OwnerUserId", "TargetLanguage", "State" });

        migrationBuilder.CreateIndex(
            name: "IX_StudyPlans_OwnerUserId_TargetLanguage_Version",
            schema: "ai",
            table: "StudyPlans",
            columns: new[] { "OwnerUserId", "TargetLanguage", "Version" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "StudyPlanItems",
            schema: "ai");

        migrationBuilder.DropTable(
            name: "StudyPlans",
            schema: "ai");
    }
}
