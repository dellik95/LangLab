using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206155824_AddWave10TaxonomyAndLocalization : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ContentCategories",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Slug = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                DisplayOrder = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentCategories", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ContentCategoryLinks",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentCategoryLinks", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ContentTagLinks",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EntityType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TagId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentTagLinks", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ContentTags",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Slug = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentTags", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LocalizedTexts",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EntityType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Field = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Locale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Value = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LocalizedTexts", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ContentCategories_Slug",
            schema: "content",
            table: "ContentCategories",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ContentCategoryLinks_CourseId",
            schema: "content",
            table: "ContentCategoryLinks",
            column: "CourseId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ContentTagLinks_EntityType_EntityId_TagId",
            schema: "content",
            table: "ContentTagLinks",
            columns: new[] { "EntityType", "EntityId", "TagId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ContentTags_Slug",
            schema: "content",
            table: "ContentTags",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LocalizedTexts_EntityType_EntityId_Field_Locale",
            schema: "content",
            table: "LocalizedTexts",
            columns: new[] { "EntityType", "EntityId", "Field", "Locale" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ContentCategories",
            schema: "content");

        migrationBuilder.DropTable(
            name: "ContentCategoryLinks",
            schema: "content");

        migrationBuilder.DropTable(
            name: "ContentTagLinks",
            schema: "content");

        migrationBuilder.DropTable(
            name: "ContentTags",
            schema: "content");

        migrationBuilder.DropTable(
            name: "LocalizedTexts",
            schema: "content");
    }
}
