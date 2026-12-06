using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206151636_AddCustomBlockTemplates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CustomBlockTemplates",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                IconName = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                BlockJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomBlockTemplates", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CustomBlockTemplates_CreatedAtUtc",
            schema: "content",
            table: "CustomBlockTemplates",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_CustomBlockTemplates_TargetLanguage_Category",
            schema: "content",
            table: "CustomBlockTemplates",
            columns: new[] { "TargetLanguage", "Category" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CustomBlockTemplates",
            schema: "content");
    }
}
