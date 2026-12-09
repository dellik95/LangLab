using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201214322_AddPrivacyDataRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DataRequests",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                DownloadToken = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DataRequests", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DataRequests_ExpiresAtUtc",
            schema: "identity",
            table: "DataRequests",
            column: "ExpiresAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_DataRequests_OwnerId_CreatedAtUtc",
            schema: "identity",
            table: "DataRequests",
            columns: new[] { "OwnerId", "CreatedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DataRequests",
            schema: "identity");
    }
}
