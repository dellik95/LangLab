using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Speech.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225124936_InitialSpeech : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "speech");

        migrationBuilder.CreateTable(
            name: "DeletionReceipts",
            schema: "speech",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RecordsDeleted = table.Column<int>(type: "int", nullable: false),
                RecordsAnonymized = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DeletionReceipts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "speech",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RetryCount = table.Column<int>(type: "int", nullable: false),
                Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                DedupeKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PendingSpeechGenerations",
            schema: "speech",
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
            name: "ProcessedMessages",
            schema: "speech",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                HandlerName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProcessedMessages", x => new { x.MessageId, x.HandlerName });
            });

        migrationBuilder.CreateTable(
            name: "SpeechAudioAssets",
            schema: "speech",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Language = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Voice = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                NormalizedText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                AudioData = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                ByteSize = table.Column<int>(type: "int", nullable: false),
                Provider = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SpeechAudioAssets", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DedupeKey",
            schema: "speech",
            table: "OutboxMessages",
            column: "DedupeKey",
            unique: true,
            filter: "[DedupeKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAtUtc",
            schema: "speech",
            table: "OutboxMessages",
            column: "ProcessedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_PendingSpeechGenerations_ExpiresAtUtc",
            schema: "speech",
            table: "PendingSpeechGenerations",
            column: "ExpiresAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_SpeechAudioAssets_ContentHash",
            schema: "speech",
            table: "SpeechAudioAssets",
            column: "ContentHash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DeletionReceipts",
            schema: "speech");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "speech");

        migrationBuilder.DropTable(
            name: "PendingSpeechGenerations",
            schema: "speech");

        migrationBuilder.DropTable(
            name: "ProcessedMessages",
            schema: "speech");

        migrationBuilder.DropTable(
            name: "SpeechAudioAssets",
            schema: "speech");
    }
}
