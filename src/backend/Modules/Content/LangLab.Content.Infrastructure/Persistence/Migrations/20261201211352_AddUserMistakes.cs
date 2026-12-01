using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201211352_AddUserMistakes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UserMistakes",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PromptPreview = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                ExpectedAnswer = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                LastSubmittedAnswer = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                WrongCount = table.Column<int>(type: "int", nullable: false),
                ConsecutiveCorrectCount = table.Column<int>(type: "int", nullable: false),
                LastMistakeAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                MasteredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserMistakes", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_UserMistakes_UserId_TargetLanguage_MasteredAtUtc_LastMistakeAtUtc",
            schema: "content",
            table: "UserMistakes",
            columns: new[] { "UserId", "TargetLanguage", "MasteredAtUtc", "LastMistakeAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_UserMistakes_UserId_TargetLanguage_SourceType_SourceId",
            schema: "content",
            table: "UserMistakes",
            columns: new[] { "UserId", "TargetLanguage", "SourceType", "SourceId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UserMistakes",
            schema: "content");
    }
}
