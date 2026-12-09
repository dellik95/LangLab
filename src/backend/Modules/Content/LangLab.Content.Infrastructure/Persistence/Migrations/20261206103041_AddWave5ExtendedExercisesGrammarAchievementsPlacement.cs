using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Content.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206103041_AddWave5ExtendedExercisesGrammarAchievementsPlacement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DraftAnswerJson",
            schema: "content",
            table: "ExerciseSessionItems",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "GradeStatus",
            schema: "content",
            table: "ExerciseSessionItems",
            type: "nvarchar(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "Graded");

        migrationBuilder.AddColumn<bool>(
            name: "IsSkipped",
            schema: "content",
            table: "ExerciseSessionItems",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "AchievementDefinitions",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Icon = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                TitleUk = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                TitleEn = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                DescriptionUk = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                DescriptionEn = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                MetricKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TargetValue = table.Column<int>(type: "int", nullable: false),
                XpReward = table.Column<int>(type: "int", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AchievementDefinitions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DailyChallenges",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TitleUk = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                TitleEn = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                DescriptionUk = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                DescriptionEn = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                MetricKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TargetValue = table.Column<int>(type: "int", nullable: false),
                XpReward = table.Column<int>(type: "int", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DailyChallenges", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "GrammarTopics",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Slug = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                TitleUk = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                TitleEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Category = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                LevelCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SummaryUk = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                SummaryEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                ExplanationUk = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ExplanationEn = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Formula = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                RulesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CommonMistakesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RowVersion = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GrammarTopics", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlacementAttempts",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InstructionLocale = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                CurrentBand = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                TotalPlannedQuestions = table.Column<int>(type: "int", nullable: false),
                RecommendedLevel = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                ScorePercent = table.Column<int>(type: "int", nullable: false),
                CorrectCount = table.Column<int>(type: "int", nullable: false),
                Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                StrengthsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                FocusAreasJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                BreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlacementAttempts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RewardRuleVersions",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                LessonCompletedXp = table.Column<int>(type: "int", nullable: false),
                PracticeCompletedXp = table.Column<int>(type: "int", nullable: false),
                SrsSessionCompletedXp = table.Column<int>(type: "int", nullable: false),
                DailyGoalBonusXp = table.Column<int>(type: "int", nullable: false),
                Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RewardRuleVersions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UserAchievements",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                AchievementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProgressValue = table.Column<int>(type: "int", nullable: false),
                TargetValue = table.Column<int>(type: "int", nullable: false),
                UnlockedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                XpAwarded = table.Column<int>(type: "int", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserAchievements", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserAchievements_AchievementDefinitions_AchievementId",
                    column: x => x.AchievementId,
                    principalSchema: "content",
                    principalTable: "AchievementDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserDailyChallenges",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetLanguage = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                ChallengeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LocalDate = table.Column<DateOnly>(type: "date", nullable: false),
                ProgressValue = table.Column<int>(type: "int", nullable: false),
                TargetValue = table.Column<int>(type: "int", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                XpAwarded = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserDailyChallenges", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserDailyChallenges_DailyChallenges_ChallengeId",
                    column: x => x.ChallengeId,
                    principalSchema: "content",
                    principalTable: "DailyChallenges",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "GrammarExamples",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                GrammarTopicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                TranslationUk = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                TranslationEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                NoteUk = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                NoteEn = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                Position = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GrammarExamples", x => x.Id);
                table.ForeignKey(
                    name: "FK_GrammarExamples_GrammarTopics_GrammarTopicId",
                    column: x => x.GrammarTopicId,
                    principalSchema: "content",
                    principalTable: "GrammarTopics",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "GrammarExerciseLinks",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                GrammarTopicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExerciseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GrammarExerciseLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_GrammarExerciseLinks_Exercises_ExerciseId",
                    column: x => x.ExerciseId,
                    principalSchema: "content",
                    principalTable: "Exercises",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_GrammarExerciseLinks_GrammarTopics_GrammarTopicId",
                    column: x => x.GrammarTopicId,
                    principalSchema: "content",
                    principalTable: "GrammarTopics",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlacementAnswers",
            schema: "content",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                QuestionId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                LevelBand = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Skill = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                SelectedOptionIndex = table.Column<int>(type: "int", nullable: false),
                IsCorrect = table.Column<bool>(type: "bit", nullable: false),
                AnsweredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlacementAnswers", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlacementAnswers_PlacementAttempts_AttemptId",
                    column: x => x.AttemptId,
                    principalSchema: "content",
                    principalTable: "PlacementAttempts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AchievementDefinitions_Code",
            schema: "content",
            table: "AchievementDefinitions",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DailyChallenges_Code",
            schema: "content",
            table: "DailyChallenges",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GrammarExamples_GrammarTopicId_Position",
            schema: "content",
            table: "GrammarExamples",
            columns: new[] { "GrammarTopicId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_GrammarExerciseLinks_ExerciseId",
            schema: "content",
            table: "GrammarExerciseLinks",
            column: "ExerciseId");

        migrationBuilder.CreateIndex(
            name: "IX_GrammarExerciseLinks_GrammarTopicId_ExerciseId",
            schema: "content",
            table: "GrammarExerciseLinks",
            columns: new[] { "GrammarTopicId", "ExerciseId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GrammarTopics_TargetLanguage_Slug",
            schema: "content",
            table: "GrammarTopics",
            columns: new[] { "TargetLanguage", "Slug" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GrammarTopics_TargetLanguage_Status_LevelCode_Category",
            schema: "content",
            table: "GrammarTopics",
            columns: new[] { "TargetLanguage", "Status", "LevelCode", "Category" });

        migrationBuilder.CreateIndex(
            name: "IX_PlacementAnswers_AttemptId_QuestionId",
            schema: "content",
            table: "PlacementAnswers",
            columns: new[] { "AttemptId", "QuestionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlacementAttempts_UserId_TargetLanguage_Status_StartedAtUtc",
            schema: "content",
            table: "PlacementAttempts",
            columns: new[] { "UserId", "TargetLanguage", "Status", "StartedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_RewardRuleVersions_Version",
            schema: "content",
            table: "RewardRuleVersions",
            column: "Version",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserAchievements_AchievementId",
            schema: "content",
            table: "UserAchievements",
            column: "AchievementId");

        migrationBuilder.CreateIndex(
            name: "IX_UserAchievements_UserId_TargetLanguage_AchievementId",
            schema: "content",
            table: "UserAchievements",
            columns: new[] { "UserId", "TargetLanguage", "AchievementId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserDailyChallenges_ChallengeId",
            schema: "content",
            table: "UserDailyChallenges",
            column: "ChallengeId");

        migrationBuilder.CreateIndex(
            name: "IX_UserDailyChallenges_UserId_TargetLanguage_ChallengeId_LocalDate",
            schema: "content",
            table: "UserDailyChallenges",
            columns: new[] { "UserId", "TargetLanguage", "ChallengeId", "LocalDate" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "GrammarExamples",
            schema: "content");

        migrationBuilder.DropTable(
            name: "GrammarExerciseLinks",
            schema: "content");

        migrationBuilder.DropTable(
            name: "PlacementAnswers",
            schema: "content");

        migrationBuilder.DropTable(
            name: "RewardRuleVersions",
            schema: "content");

        migrationBuilder.DropTable(
            name: "UserAchievements",
            schema: "content");

        migrationBuilder.DropTable(
            name: "UserDailyChallenges",
            schema: "content");

        migrationBuilder.DropTable(
            name: "GrammarTopics",
            schema: "content");

        migrationBuilder.DropTable(
            name: "PlacementAttempts",
            schema: "content");

        migrationBuilder.DropTable(
            name: "AchievementDefinitions",
            schema: "content");

        migrationBuilder.DropTable(
            name: "DailyChallenges",
            schema: "content");

        migrationBuilder.DropColumn(
            name: "DraftAnswerJson",
            schema: "content",
            table: "ExerciseSessionItems");

        migrationBuilder.DropColumn(
            name: "GradeStatus",
            schema: "content",
            table: "ExerciseSessionItems");

        migrationBuilder.DropColumn(
            name: "IsSkipped",
            schema: "content",
            table: "ExerciseSessionItems");
    }
}
