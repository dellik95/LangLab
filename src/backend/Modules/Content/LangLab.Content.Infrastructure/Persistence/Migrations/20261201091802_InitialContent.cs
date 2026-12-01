using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201091802_InitialContent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "content");

        migrationBuilder.CreateTable(
            name: "ImportMaps",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SourceKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                SourceHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetEntityType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                ImportedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                HasManualEdits = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ImportMaps", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Languages",
            schema: "content",
            columns: table => new
            {
                Code = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                DefaultVariant = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                NativeName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayNamesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                LevelScale = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                WritingDirection = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                AccentColor = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                SpecialCharsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                TtsVoice = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SttLocale = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                NormalizationProfile = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Languages", x => x.Code);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "content",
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
            name: "ProcessedMessages",
            schema: "content",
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
            name: "Courses",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Slug = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LevelScale = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                CoverUrl = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Courses", x => x.Id);
                table.ForeignKey(
                    name: "FK_Courses_Languages_TargetLanguage",
                    column: x => x.TargetLanguage,
                    principalSchema: "content",
                    principalTable: "Languages",
                    principalColumn: "Code",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Modules",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Modules", x => x.Id);
                table.ForeignKey(
                    name: "FK_Modules_Courses_CourseId",
                    column: x => x.CourseId,
                    principalSchema: "content",
                    principalTable: "Courses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Lessons",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Slug = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                TheoryText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ExamplesText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SourceKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                SourceManaged = table.Column<bool>(type: "bit", nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Lessons", x => x.Id);
                table.ForeignKey(
                    name: "FK_Lessons_Modules_ModuleId",
                    column: x => x.ModuleId,
                    principalSchema: "content",
                    principalTable: "Modules",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            schema: "content",
            table: "Languages",
            columns: new[] { "Code", "AccentColor", "DefaultVariant", "DisplayNamesJson", "IsEnabled", "LevelScale", "NativeName", "NormalizationProfile", "SpecialCharsJson", "SttLocale", "TtsVoice", "WritingDirection" },
            values: new object[] { "es", "#F5A623", "es-ES", "{\"uk\":\"Іспанська\",\"en\":\"Spanish\"}", true, "CEFR", "Español", "es-default", "[\"ñ\",\"á\",\"é\",\"í\",\"ó\",\"ú\",\"ü\",\"¿\",\"¡\"]", "es-ES", "es-ES-ElviraNeural", "Ltr" });

        migrationBuilder.CreateIndex(
            name: "IX_Courses_Slug",
            schema: "content",
            table: "Courses",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Courses_TargetLanguage_Status_LevelCode",
            schema: "content",
            table: "Courses",
            columns: new[] { "TargetLanguage", "Status", "LevelCode" });

        migrationBuilder.CreateIndex(
            name: "IX_ImportMaps_SourceKey",
            schema: "content",
            table: "ImportMaps",
            column: "SourceKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Lessons_ModuleId_Position",
            schema: "content",
            table: "Lessons",
            columns: new[] { "ModuleId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_Lessons_ModuleId_Slug",
            schema: "content",
            table: "Lessons",
            columns: new[] { "ModuleId", "Slug" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Lessons_SourceKey",
            schema: "content",
            table: "Lessons",
            column: "SourceKey",
            unique: true,
            filter: "[SourceKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Modules_CourseId_Position",
            schema: "content",
            table: "Modules",
            columns: new[] { "CourseId", "Position" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DedupeKey",
            schema: "content",
            table: "OutboxMessages",
            column: "DedupeKey",
            unique: true,
            filter: "[DedupeKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAtUtc",
            schema: "content",
            table: "OutboxMessages",
            column: "ProcessedAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ImportMaps",
            schema: "content");

        migrationBuilder.DropTable(
            name: "Lessons",
            schema: "content");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "content");

        migrationBuilder.DropTable(
            name: "ProcessedMessages",
            schema: "content");

        migrationBuilder.DropTable(
            name: "Modules",
            schema: "content");

        migrationBuilder.DropTable(
            name: "Courses",
            schema: "content");

        migrationBuilder.DropTable(
            name: "Languages",
            schema: "content");
    }
}
