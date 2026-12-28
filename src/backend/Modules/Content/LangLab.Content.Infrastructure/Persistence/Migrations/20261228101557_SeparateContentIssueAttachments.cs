using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261228101557_SeparateContentIssueAttachments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ContentIssueAttachments",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                MimeType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ContentBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                UploadedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentIssueAttachments", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ContentIssueAttachments_CreatedAtUtc",
            schema: "content",
            table: "ContentIssueAttachments",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_ContentIssueAttachments_LessonId",
            schema: "content",
            table: "ContentIssueAttachments",
            column: "LessonId");

        // Move any previously uploaded issue report images out of the lesson Media Library into ContentIssueAttachments.
        migrationBuilder.Sql("""
            INSERT INTO [content].[ContentIssueAttachments]
                ([Id], [LessonId], [FileName], [MimeType], [SizeBytes], [Sha256], [ContentBytes], [UploadedBy], [CreatedAtUtc])
            SELECT
                [Id],
                '00000000-0000-0000-0000-000000000000',
                [FileName],
                [MimeType],
                [SizeBytes],
                [Sha256],
                CAST('' AS XML).value('xs:base64Binary(sql:column("ImageBase64"))', 'VARBINARY(MAX)'),
                COALESCE([UploadedBy], '00000000-0000-0000-0000-000000000000'),
                [CreatedAtUtc]
            FROM [content].[MediaAssets]
            WHERE ([StorageKey] LIKE 'issue-attachments/%' OR [StorageKey] LIKE 'issue-screenshots/%')
              AND [ImageBase64] IS NOT NULL;

            UPDATE [content].[ContentIssueReports]
            SET [AttachmentsJson] = REPLACE([AttachmentsJson], '/api/media/', '/api/content/issue-attachments/')
            WHERE [AttachmentsJson] LIKE '%/api/media/%';

            DELETE FROM [content].[MediaAssets]
            WHERE [StorageKey] LIKE 'issue-attachments/%' OR [StorageKey] LIKE 'issue-screenshots/%';
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ContentIssueAttachments",
            schema: "content");
    }
}
