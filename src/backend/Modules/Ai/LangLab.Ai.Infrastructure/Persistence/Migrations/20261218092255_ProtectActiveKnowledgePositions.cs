using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261218092255_ProtectActiveKnowledgePositions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Title",
            schema: "ai",
            table: "KnowledgeChunks",
            type: "nvarchar(402)",
            maxLength: 402,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300);

        migrationBuilder.AddColumn<int>(
            name: "ActivePosition",
            schema: "ai",
            table: "KnowledgeChunks",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "VectorPendingSinceUtc",
            schema: "ai",
            table: "KnowledgeChunks",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_LessonId_ActivePosition",
            schema: "ai",
            table: "KnowledgeChunks",
            columns: new[] { "LessonId", "ActivePosition" },
            unique: true,
            filter: "[ActivePosition] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_KnowledgeChunks_LessonId_ActivePosition",
            schema: "ai",
            table: "KnowledgeChunks");

        migrationBuilder.DropColumn(
            name: "ActivePosition",
            schema: "ai",
            table: "KnowledgeChunks");

        migrationBuilder.DropColumn(
            name: "VectorPendingSinceUtc",
            schema: "ai",
            table: "KnowledgeChunks");

        migrationBuilder.AlterColumn<string>(
            name: "Title",
            schema: "ai",
            table: "KnowledgeChunks",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(402)",
            oldMaxLength: 402);
    }
}
