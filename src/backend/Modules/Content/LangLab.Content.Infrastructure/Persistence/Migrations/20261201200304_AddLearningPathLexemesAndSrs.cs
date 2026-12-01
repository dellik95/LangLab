using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201200304_AddLearningPathLexemesAndSrs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CourseEnrollments",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CourseEnrollments", x => x.Id);
                table.ForeignKey(
                    name: "FK_CourseEnrollments_Courses_CourseId",
                    column: x => x.CourseId,
                    principalSchema: "content",
                    principalTable: "Courses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Lexemes",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Lemma = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                NormalizedLemma = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                PartOfSpeech = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                GrammarAttributesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                PronunciationIpa = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Lexemes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LessonLexemes",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LexemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                ContextExample = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LessonLexemes", x => x.Id);
                table.ForeignKey(
                    name: "FK_LessonLexemes_Lessons_LessonId",
                    column: x => x.LessonId,
                    principalSchema: "content",
                    principalTable: "Lessons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_LessonLexemes_Lexemes_LexemeId",
                    column: x => x.LexemeId,
                    principalSchema: "content",
                    principalTable: "Lexemes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "LexemeTranslations",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LexemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Translation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LexemeTranslations", x => x.Id);
                table.ForeignKey(
                    name: "FK_LexemeTranslations_Lexemes_LexemeId",
                    column: x => x.LexemeId,
                    principalSchema: "content",
                    principalTable: "Lexemes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserWords",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                LexemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Lemma = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                Translation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                Example = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                Topic = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                PartOfSpeech = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                PronunciationIpa = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SourceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                IsFavorite = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserWords", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserWords_Lexemes_LexemeId",
                    column: x => x.LexemeId,
                    principalSchema: "content",
                    principalTable: "Lexemes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "UserWordReviewStates",
            schema: "content",
            columns: table => new
            {
                UserWordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AlgorithmVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                DueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                IntervalDays = table.Column<double>(type: "float", nullable: false),
                Stability = table.Column<double>(type: "float", nullable: false),
                Difficulty = table.Column<double>(type: "float", nullable: false),
                Repetitions = table.Column<int>(type: "int", nullable: false),
                Lapses = table.Column<int>(type: "int", nullable: false),
                LastReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserWordReviewStates", x => x.UserWordId);
                table.ForeignKey(
                    name: "FK_UserWordReviewStates_UserWords_UserWordId",
                    column: x => x.UserWordId,
                    principalSchema: "content",
                    principalTable: "UserWords",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WordReviewEvents",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserWordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Rating = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                AlgorithmVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                PreviousDueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                NextDueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                NewIntervalDays = table.Column<double>(type: "float", nullable: false),
                ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WordReviewEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_WordReviewEvents_UserWords_UserWordId",
                    column: x => x.UserWordId,
                    principalSchema: "content",
                    principalTable: "UserWords",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CourseEnrollments_CourseId",
            schema: "content",
            table: "CourseEnrollments",
            column: "CourseId");

        migrationBuilder.CreateIndex(
            name: "IX_CourseEnrollments_UserId_CourseId",
            schema: "content",
            table: "CourseEnrollments",
            columns: new[] { "UserId", "CourseId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LessonLexemes_LessonId_LexemeId",
            schema: "content",
            table: "LessonLexemes",
            columns: new[] { "LessonId", "LexemeId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LessonLexemes_LessonId_Position",
            schema: "content",
            table: "LessonLexemes",
            columns: new[] { "LessonId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_LessonLexemes_LexemeId",
            schema: "content",
            table: "LessonLexemes",
            column: "LexemeId");

        migrationBuilder.CreateIndex(
            name: "IX_Lexemes_TargetLanguage_NormalizedLemma_PartOfSpeech",
            schema: "content",
            table: "Lexemes",
            columns: new[] { "TargetLanguage", "NormalizedLemma", "PartOfSpeech" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LexemeTranslations_LexemeId_InstructionLocale",
            schema: "content",
            table: "LexemeTranslations",
            columns: new[] { "LexemeId", "InstructionLocale" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserWordReviewStates_DueAtUtc",
            schema: "content",
            table: "UserWordReviewStates",
            column: "DueAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_UserWords_LexemeId",
            schema: "content",
            table: "UserWords",
            column: "LexemeId");

        migrationBuilder.CreateIndex(
            name: "IX_UserWords_UserId_LexemeId",
            schema: "content",
            table: "UserWords",
            columns: new[] { "UserId", "LexemeId" },
            unique: true,
            filter: "[LexemeId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserWords_UserId_TargetLanguage_CreatedAtUtc",
            schema: "content",
            table: "UserWords",
            columns: new[] { "UserId", "TargetLanguage", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_WordReviewEvents_UserId_RequestId",
            schema: "content",
            table: "WordReviewEvents",
            columns: new[] { "UserId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WordReviewEvents_UserWordId_ReviewedAtUtc",
            schema: "content",
            table: "WordReviewEvents",
            columns: new[] { "UserWordId", "ReviewedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CourseEnrollments",
            schema: "content");

        migrationBuilder.DropTable(
            name: "LessonLexemes",
            schema: "content");

        migrationBuilder.DropTable(
            name: "LexemeTranslations",
            schema: "content");

        migrationBuilder.DropTable(
            name: "UserWordReviewStates",
            schema: "content");

        migrationBuilder.DropTable(
            name: "WordReviewEvents",
            schema: "content");

        migrationBuilder.DropTable(
            name: "UserWords",
            schema: "content");

        migrationBuilder.DropTable(
            name: "Lexemes",
            schema: "content");
    }
}
