using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214143939_TrackSpeechGeneration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PendingSpeechGenerations",
            schema: "content",
            columns: table => new
            {
                Digest = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PendingSpeechGenerations", x => x.Digest);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PendingSpeechGenerations_ExpiresAtUtc",
            schema: "content",
            table: "PendingSpeechGenerations",
            column: "ExpiresAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PendingSpeechGenerations",
            schema: "content");
    }
}
