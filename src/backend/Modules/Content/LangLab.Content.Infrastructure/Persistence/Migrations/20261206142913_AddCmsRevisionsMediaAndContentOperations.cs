using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206142913_AddCmsRevisionsMediaAndContentOperations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsDemoPreview",
            schema: "content",
            table: "Lessons",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "PublishedRevisionId",
            schema: "content",
            table: "Lessons",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ReviewComment",
            schema: "content",
            table: "Lessons",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ReviewStatus",
            schema: "content",
            table: "Lessons",
            type: "nvarchar(24)",
            maxLength: 24,
            nullable: false,
            defaultValue: "Draft");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ReviewedAtUtc",
            schema: "content",
            table: "Lessons",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ReviewedBy",
            schema: "content",
            table: "Lessons",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "SubmittedForReviewAtUtc",
            schema: "content",
            table: "Lessons",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CoverAssetId",
            schema: "content",
            table: "Courses",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ContentImportJobs",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Kind = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                AdapterName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                DryRun = table.Column<bool>(type: "bit", nullable: false),
                SummaryReportJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ErrorLogJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ExecutedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentImportJobs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ContentIssueReports",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                ReportedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                ResolvedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ResolutionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                ResolvedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentIssueReports", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LessonRevisions",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                RevisionNumber = table.Column<int>(type: "int", nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                TheoryText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ExamplesText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ContentJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ChangeSummary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                IsPublishedSnapshot = table.Column<bool>(type: "bit", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LessonRevisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_LessonRevisions_Lessons_LessonId",
                    column: x => x.LessonId,
                    principalSchema: "content",
                    principalTable: "Lessons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "MediaAssets",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StorageKey = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                PublicUrl = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                FileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                MimeType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                AltText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Language = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                TranscriptText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SubtitlesVtt = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ScanStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                UploadedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MediaAssets", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ContentImportJobs_CreatedAtUtc",
            schema: "content",
            table: "ContentImportJobs",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_ContentIssueReports_LessonId",
            schema: "content",
            table: "ContentIssueReports",
            column: "LessonId");

        migrationBuilder.CreateIndex(
            name: "IX_ContentIssueReports_Status_CreatedAtUtc",
            schema: "content",
            table: "ContentIssueReports",
            columns: new[] { "Status", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_LessonRevisions_LessonId_RevisionNumber",
            schema: "content",
            table: "LessonRevisions",
            columns: new[] { "LessonId", "RevisionNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MediaAssets_Kind_CreatedAtUtc",
            schema: "content",
            table: "MediaAssets",
            columns: new[] { "Kind", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_MediaAssets_Sha256",
            schema: "content",
            table: "MediaAssets",
            column: "Sha256");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ContentImportJobs",
            schema: "content");

        migrationBuilder.DropTable(
            name: "ContentIssueReports",
            schema: "content");

        migrationBuilder.DropTable(
            name: "LessonRevisions",
            schema: "content");

        migrationBuilder.DropTable(
            name: "MediaAssets",
            schema: "content");

        migrationBuilder.DropColumn(
            name: "IsDemoPreview",
            schema: "content",
            table: "Lessons");

        migrationBuilder.DropColumn(
            name: "PublishedRevisionId",
            schema: "content",
            table: "Lessons");

        migrationBuilder.DropColumn(
            name: "ReviewComment",
            schema: "content",
            table: "Lessons");

        migrationBuilder.DropColumn(
            name: "ReviewStatus",
            schema: "content",
            table: "Lessons");

        migrationBuilder.DropColumn(
            name: "ReviewedAtUtc",
            schema: "content",
            table: "Lessons");

        migrationBuilder.DropColumn(
            name: "ReviewedBy",
            schema: "content",
            table: "Lessons");

        migrationBuilder.DropColumn(
            name: "SubmittedForReviewAtUtc",
            schema: "content",
            table: "Lessons");

        migrationBuilder.DropColumn(
            name: "CoverAssetId",
            schema: "content",
            table: "Courses");
    }
}
