using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201144938_AddLessonInteractiveContentAndProgress : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ContentJson",
            schema: "content",
            table: "Lessons",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "LessonProgresses",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProgressPercent = table.Column<int>(type: "int", nullable: false),
                IsCompleted = table.Column<bool>(type: "bit", nullable: false),
                StateJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LessonProgresses", x => x.Id);
                table.ForeignKey(
                    name: "FK_LessonProgresses_Lessons_LessonId",
                    column: x => x.LessonId,
                    principalSchema: "content",
                    principalTable: "Lessons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_LessonProgresses_LessonId",
            schema: "content",
            table: "LessonProgresses",
            column: "LessonId");

        migrationBuilder.CreateIndex(
            name: "IX_LessonProgresses_UserId",
            schema: "content",
            table: "LessonProgresses",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_LessonProgresses_UserId_LessonId",
            schema: "content",
            table: "LessonProgresses",
            columns: new[] { "UserId", "LessonId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "LessonProgresses",
            schema: "content");

        migrationBuilder.DropColumn(
            name: "ContentJson",
            schema: "content",
            table: "Lessons");
    }
}
