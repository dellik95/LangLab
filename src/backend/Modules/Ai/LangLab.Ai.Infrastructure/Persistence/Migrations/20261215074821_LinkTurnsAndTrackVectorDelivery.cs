using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261215074821_LinkTurnsAndTrackVectorDelivery : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "VectorSynced",
            schema: "ai",
            table: "KnowledgeChunks",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "Attempt",
            schema: "ai",
            table: "AiMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Guid>(
            name: "ReplyToMessageId",
            schema: "ai",
            table: "AiMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_LessonId_Id",
            schema: "ai",
            table: "KnowledgeChunks",
            columns: new[] { "LessonId", "Id" },
            filter: "[VectorSynced] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_AiMessages_ReplyToMessageId",
            schema: "ai",
            table: "AiMessages",
            column: "ReplyToMessageId",
            unique: true,
            filter: "[ReplyToMessageId] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_KnowledgeChunks_LessonId_Id",
            schema: "ai",
            table: "KnowledgeChunks");

        migrationBuilder.DropIndex(
            name: "IX_AiMessages_ReplyToMessageId",
            schema: "ai",
            table: "AiMessages");

        migrationBuilder.DropColumn(
            name: "VectorSynced",
            schema: "ai",
            table: "KnowledgeChunks");

        migrationBuilder.DropColumn(
            name: "Attempt",
            schema: "ai",
            table: "AiMessages");

        migrationBuilder.DropColumn(
            name: "ReplyToMessageId",
            schema: "ai",
            table: "AiMessages");
    }
}
