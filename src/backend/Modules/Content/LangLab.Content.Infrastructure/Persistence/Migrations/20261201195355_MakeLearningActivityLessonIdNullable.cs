using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201195355_MakeLearningActivityLessonIdNullable : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_LearningActivities_Lessons_LessonId",
            schema: "content",
            table: "LearningActivities");

        migrationBuilder.AlterColumn<Guid>(
            name: "LessonId",
            schema: "content",
            table: "LearningActivities",
            type: "uniqueidentifier",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier");

        migrationBuilder.AddForeignKey(
            name: "FK_LearningActivities_Lessons_LessonId",
            schema: "content",
            table: "LearningActivities",
            column: "LessonId",
            principalSchema: "content",
            principalTable: "Lessons",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_LearningActivities_Lessons_LessonId",
            schema: "content",
            table: "LearningActivities");

        migrationBuilder.AlterColumn<Guid>(
            name: "LessonId",
            schema: "content",
            table: "LearningActivities",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier",
            oldNullable: true);

        migrationBuilder.AddForeignKey(
            name: "FK_LearningActivities_Lessons_LessonId",
            schema: "content",
            table: "LearningActivities",
            column: "LessonId",
            principalSchema: "content",
            principalTable: "Lessons",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}
