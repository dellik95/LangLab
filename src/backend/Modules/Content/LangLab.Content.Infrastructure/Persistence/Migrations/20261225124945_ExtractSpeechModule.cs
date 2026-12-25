using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225124945_ExtractSpeechModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PendingSpeechGenerations",
            schema: "content");

        migrationBuilder.DropTable(
            name: "SpeechAudioAssets",
            schema: "content");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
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

        migrationBuilder.CreateTable(
            name: "SpeechAudioAssets",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AudioData = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                ByteSize = table.Column<int>(type: "int", nullable: false),
                ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Language = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                NormalizedText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Provider = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Voice = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SpeechAudioAssets", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PendingSpeechGenerations_ExpiresAtUtc",
            schema: "content",
            table: "PendingSpeechGenerations",
            column: "ExpiresAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_SpeechAudioAssets_ContentHash",
            schema: "content",
            table: "SpeechAudioAssets",
            column: "ContentHash",
            unique: true);
    }
}
