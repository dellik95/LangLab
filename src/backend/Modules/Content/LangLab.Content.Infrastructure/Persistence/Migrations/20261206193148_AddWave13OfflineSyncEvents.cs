using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206193148_AddWave13OfflineSyncEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "OfflineSyncEvents",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClientEventId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OfflineSyncEvents", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OfflineSyncEvents_ProcessedAtUtc",
            schema: "content",
            table: "OfflineSyncEvents",
            column: "ProcessedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_OfflineSyncEvents_UserId_ClientEventId",
            schema: "content",
            table: "OfflineSyncEvents",
            columns: new[] { "UserId", "ClientEventId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "OfflineSyncEvents",
            schema: "content");
    }
}
