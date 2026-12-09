using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Leaderboards;
using LangLab.Content.Domain.Offline;
using LangLab.Content.Domain.Taxonomy;
using LangLab.Content.Domain.Teams;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Content.Infrastructure.Persistence;

public sealed class ContentDbContext(DbContextOptions<ContentDbContext> options) : DbContext(options)
{
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseModule> Modules => Set<CourseModule>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<LessonProgress> LessonProgresses => Set<LessonProgress>();
    public DbSet<LearningActivity> LearningActivities => Set<LearningActivity>();
    public DbSet<XpTransaction> XpTransactions => Set<XpTransaction>();
    public DbSet<UserLanguageStats> UserLanguageStats => Set<UserLanguageStats>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<ExerciseOption> ExerciseOptions => Set<ExerciseOption>();
    public DbSet<LessonExercise> LessonExercises => Set<LessonExercise>();
    public DbSet<ExerciseSession> ExerciseSessions => Set<ExerciseSession>();
    public DbSet<ExerciseSessionItem> ExerciseSessionItems => Set<ExerciseSessionItem>();
    public DbSet<ExerciseAttempt> ExerciseAttempts => Set<ExerciseAttempt>();
    public DbSet<CourseEnrollment> CourseEnrollments => Set<CourseEnrollment>();
    public DbSet<Lexeme> Lexemes => Set<Lexeme>();
    public DbSet<LexemeTranslation> LexemeTranslations => Set<LexemeTranslation>();
    public DbSet<LessonLexeme> LessonLexemes => Set<LessonLexeme>();
    public DbSet<UserWord> UserWords => Set<UserWord>();
    public DbSet<UserWordReviewState> UserWordReviewStates => Set<UserWordReviewState>();
    public DbSet<WordReviewEvent> WordReviewEvents => Set<WordReviewEvent>();
    public DbSet<UserMistake> UserMistakes => Set<UserMistake>();
    public DbSet<SpeechAudioAsset> SpeechAudioAssets => Set<SpeechAudioAsset>();
    public DbSet<GrammarTopic> GrammarTopics => Set<GrammarTopic>();
    public DbSet<GrammarExample> GrammarExamples => Set<GrammarExample>();
    public DbSet<GrammarExerciseLink> GrammarExerciseLinks => Set<GrammarExerciseLink>();
    public DbSet<AchievementDefinition> AchievementDefinitions => Set<AchievementDefinition>();
    public DbSet<UserAchievement> UserAchievements => Set<UserAchievement>();
    public DbSet<DailyChallenge> DailyChallenges => Set<DailyChallenge>();
    public DbSet<UserDailyChallenge> UserDailyChallenges => Set<UserDailyChallenge>();
    public DbSet<RewardRuleVersion> RewardRuleVersions => Set<RewardRuleVersion>();
    public DbSet<PlacementAttempt> PlacementAttempts => Set<PlacementAttempt>();
    public DbSet<PlacementAnswer> PlacementAnswers => Set<PlacementAnswer>();
    public DbSet<LessonRevision> LessonRevisions => Set<LessonRevision>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<ContentImportJob> ContentImportJobs => Set<ContentImportJob>();
    public DbSet<ContentIssueReport> ContentIssueReports => Set<ContentIssueReport>();
    public DbSet<CustomBlockTemplate> CustomBlockTemplates => Set<CustomBlockTemplate>();
    public DbSet<ContentCategory> ContentCategories => Set<ContentCategory>();
    public DbSet<ContentTag> ContentTags => Set<ContentTag>();
    public DbSet<ContentTagLink> ContentTagLinks => Set<ContentTagLink>();
    public DbSet<ContentCategoryLink> ContentCategoryLinks => Set<ContentCategoryLink>();
    public DbSet<LocalizedText> LocalizedTexts => Set<LocalizedText>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamInvitation> TeamInvitations => Set<TeamInvitation>();
    public DbSet<TeamCourseAssignment> TeamCourseAssignments => Set<TeamCourseAssignment>();
    public DbSet<LeaderboardOptIn> LeaderboardOptIns => Set<LeaderboardOptIn>();
    public DbSet<GroupChallenge> GroupChallenges => Set<GroupChallenge>();
    public DbSet<OfflineSyncEvent> OfflineSyncEvents => Set<OfflineSyncEvent>();
    public DbSet<ImportMap> ImportMaps => Set<ImportMap>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ContentSchema.Name);

        modelBuilder.Entity<Language>(entity =>
        {
            entity.ToTable("Languages");
            entity.HasKey(x => x.Code);
            entity.Property(x => x.Code)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.DefaultVariant).HasMaxLength(ContentLimits.DefaultVariantMaxLength).IsRequired();
            entity.Property(x => x.NativeName).HasMaxLength(ContentLimits.NativeNameMaxLength).IsRequired();
            entity.Property(x => x.DisplayNamesJson).IsRequired();
            entity.Property(x => x.LevelScale).HasMaxLength(ContentLimits.LevelScaleMaxLength).IsRequired();
            entity.Property(x => x.WritingDirection).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.AccentColor).HasMaxLength(ContentLimits.AccentColorMaxLength).IsRequired();
            entity.Property(x => x.SpecialCharsJson).IsRequired();
            entity.Property(x => x.TtsVoice).HasMaxLength(ContentLimits.VoiceNameMaxLength).IsRequired();
            entity.Property(x => x.SttLocale).HasMaxLength(ContentLimits.SttLocaleMaxLength).IsRequired();
            entity.Property(x => x.NormalizationProfile).HasMaxLength(ContentLimits.NormalizationProfileMaxLength).IsRequired();

            entity.HasData(Language.Create(
                LanguageCode.FromTrusted(SpanishLanguageSeed.Code),
                SpanishLanguageSeed.DefaultVariant,
                SpanishLanguageSeed.NativeName,
                SpanishLanguageSeed.DisplayNamesJson,
                isEnabled: true,
                SpanishLanguageSeed.LevelScale,
                WritingDirection.Ltr,
                SpanishLanguageSeed.AccentColor,
                SpanishLanguageSeed.SpecialCharsJson,
                SpanishLanguageSeed.TtsVoice,
                SpanishLanguageSeed.SttLocale,
                SpanishLanguageSeed.NormalizationProfile));
        });

        modelBuilder.Entity<Course>(entity =>
        {
            entity.ToTable("Courses");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(ValidationLimits.SlugMaxLength).IsRequired();
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelScale).HasMaxLength(ValidationLimits.LevelScaleMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.Program).HasMaxLength(80);
            entity.Property(x => x.Title).HasMaxLength(ValidationLimits.TitleMaxLength).IsRequired();
            entity.Property(x => x.Summary).HasMaxLength(ValidationLimits.SummaryMaxLength).IsRequired();
            entity.Property(x => x.CoverUrl).HasMaxLength(ContentLimits.CoverUrlMaxLength);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasIndex(x => new { x.TargetLanguage, x.Status, x.LevelCode });

            entity.HasOne<Language>()
                .WithMany()
                .HasForeignKey(x => x.TargetLanguage)
                .HasPrincipalKey(l => l.Code)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(x => x.Modules)
                .WithOne()
                .HasForeignKey(m => m.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CourseModule>(entity =>
        {
            entity.ToTable("Modules");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(ValidationLimits.TitleMaxLength).IsRequired();
            entity.Property(x => x.Summary).HasMaxLength(ValidationLimits.SummaryMaxLength).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => new { x.CourseId, x.Position }).IsUnique();

            entity.HasMany(x => x.Lessons)
                .WithOne()
                .HasForeignKey(l => l.ModuleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Lesson>(entity =>
        {
            entity.ToTable("Lessons");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(ValidationLimits.SlugMaxLength).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(ValidationLimits.TitleMaxLength).IsRequired();
            entity.Property(x => x.Summary).HasMaxLength(ValidationLimits.SummaryMaxLength).IsRequired();
            entity.Property(x => x.TheoryText).IsRequired();
            entity.Property(x => x.ExamplesText).IsRequired();
            entity.Property(x => x.ContentJson);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.ReviewStatus)
                .HasConversion<string>()
                .HasMaxLength(24)
                .HasDefaultValue(LessonReviewStatus.Draft)
                .HasSentinel((LessonReviewStatus)(-1))
                .IsRequired();
            entity.Property(x => x.ReviewComment).HasMaxLength(1000);
            entity.Property(x => x.SourceKey).HasMaxLength(ContentLimits.SourceKeyMaxLength);
            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => new { x.ModuleId, x.Slug }).IsUnique();
            entity.HasIndex(x => new { x.ModuleId, x.Position });
            entity.HasIndex(x => x.SourceKey).IsUnique().HasFilter("[SourceKey] IS NOT NULL");
        });

        modelBuilder.Entity<LessonProgress>(entity =>
        {
            entity.ToTable("LessonProgresses");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.LastSectionId).HasMaxLength(ContentLimits.LastSectionIdMaxLength);
            entity.Property(x => x.StateJson).IsRequired();
            entity.HasIndex(x => new { x.UserId, x.LessonId }).IsUnique();
            entity.HasIndex(x => x.UserId);

            entity.HasOne<Lesson>()
                .WithMany()
                .HasForeignKey(x => x.LessonId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LearningActivity>(entity =>
        {
            entity.HasIndex(x => x.OccurredAtUtc).IncludeProperties(x => new { x.TargetLanguage, x.UserId, x.Kind });
            entity.ToTable("LearningActivities");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.Timezone).HasMaxLength(ContentLimits.TimezoneMaxLength).IsRequired();
            entity.Property(x => x.EventId).HasMaxLength(ContentLimits.EventIdMaxLength).IsRequired();

            entity.HasIndex(x => x.EventId).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.LocalDate });

            entity.HasOne<Lesson>()
                .WithMany()
                .HasForeignKey(x => x.LessonId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<XpTransaction>(entity =>
        {
            entity.ToTable("XpTransactions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.EventType).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.EventKey).HasMaxLength(ContentLimits.EventIdMaxLength).IsRequired();
            entity.Property(x => x.Timezone).HasMaxLength(ContentLimits.TimezoneMaxLength).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.EventKey }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.LocalDate });
        });

        modelBuilder.Entity<UserLanguageStats>(entity =>
        {
            entity.ToTable("UserLanguageStats");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();

            entity.HasIndex(x => new { x.UserId, x.TargetLanguage }).IsUnique();
        });

        modelBuilder.Entity<ImportMap>(entity =>
        {
            entity.ToTable("ImportMaps");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.SourceKey).HasMaxLength(ContentLimits.SourceKeyMaxLength).IsRequired();
            entity.Property(x => x.SourceHash).HasMaxLength(ContentLimits.SourceHashMaxLength).IsRequired();
            entity.Property(x => x.TargetEntityType).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.SourceKey).IsUnique();
        });

        modelBuilder.Entity<Exercise>(entity =>
        {
            entity.ToTable("Exercises");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelScale).HasMaxLength(ContentLimits.LevelScaleMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.Difficulty).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.AccentPolicy).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Direction).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Topic).HasMaxLength(ExerciseLimits.TopicMaxLength).IsRequired();
            entity.Property(x => x.Prompt).HasMaxLength(ExerciseLimits.PromptMaxLength).IsRequired();
            entity.Property(x => x.Hint).HasMaxLength(ExerciseLimits.HintMaxLength);
            entity.Property(x => x.Explanation).HasMaxLength(ExerciseLimits.ExplanationMaxLength).IsRequired();
            entity.Property(x => x.PayloadJson).IsRequired();
            entity.Property(x => x.AnswerKeyJson).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.SourceKey).HasMaxLength(ContentLimits.SourceKeyMaxLength);
            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => new { x.TargetLanguage, x.Status, x.Type, x.LevelCode });
            entity.HasIndex(x => x.SourceKey)
                .IsUnique()
                .HasFilter("[SourceKey] IS NOT NULL");

            entity.HasMany(x => x.Options)
                .WithOne()
                .HasForeignKey(o => o.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.LessonLinks)
                .WithOne()
                .HasForeignKey(le => le.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExerciseOption>(entity =>
        {
            entity.ToTable("ExerciseOptions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Text).HasMaxLength(ExerciseLimits.OptionTextMaxLength).IsRequired();
            entity.HasIndex(x => new { x.ExerciseId, x.Position });
        });

        modelBuilder.Entity<LessonExercise>(entity =>
        {
            entity.ToTable("LessonExercises");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.LessonId, x.ExerciseId }).IsUnique();
            entity.HasIndex(x => new { x.LessonId, x.Position });

            entity.HasOne<Lesson>()
                .WithMany()
                .HasForeignKey(x => x.LessonId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExerciseSession>(entity =>
        {
            entity.HasIndex(x => new { x.Status, x.CompletedAtUtc }).IncludeProperties(x => new { x.TargetLanguage, x.ScorePercent });
            entity.ToTable("ExerciseSessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.CourseSlug).HasMaxLength(ValidationLimits.SlugMaxLength);
            entity.Property(x => x.Mode).HasMaxLength(ExerciseLimits.ModeMaxLength).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.Status, x.LastActivityAtUtc });

            entity.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(i => i.SessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Attempts)
                .WithOne()
                .HasForeignKey(a => a.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExerciseSessionItem>(entity =>
        {
            entity.ToTable("ExerciseSessionItems");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ExerciseType).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.AccentPolicy).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.GradeStatus).HasMaxLength(32).HasDefaultValue("Graded").IsRequired();
            entity.Property(x => x.PromptSnapshotJson).IsRequired();
            entity.Property(x => x.AnswerKeySnapshotJson).IsRequired();
            entity.HasIndex(x => new { x.SessionId, x.Position }).IsUnique();
        });

        modelBuilder.Entity<ExerciseAttempt>(entity =>
        {
            entity.ToTable("ExerciseAttempts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(ExerciseLimits.RequestIdMaxLength).IsRequired();
            entity.Property(x => x.SubmittedAnswerJson).IsRequired();
            entity.Property(x => x.FeedbackJson).IsRequired();
            entity.HasIndex(x => new { x.SessionId, x.RequestId }).IsUnique();
            entity.HasIndex(x => x.SessionItemId);
        });

        modelBuilder.Entity<CourseEnrollment>(entity =>
        {
            entity.ToTable("CourseEnrollments");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.UserId, x.CourseId }).IsUnique();
            entity.HasOne<Course>()
                .WithMany()
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Lexeme>(entity =>
        {
            entity.ToTable("Lexemes");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.Lemma).HasMaxLength(VocabularyLimits.LemmaMaxLength).IsRequired();
            entity.Property(x => x.NormalizedLemma).HasMaxLength(VocabularyLimits.LemmaMaxLength).IsRequired();
            entity.Property(x => x.PartOfSpeech).HasMaxLength(VocabularyLimits.PartOfSpeechMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.GrammarAttributesJson).IsRequired();
            entity.Property(x => x.PronunciationIpa).HasMaxLength(VocabularyLimits.PronunciationMaxLength);
            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => new { x.TargetLanguage, x.NormalizedLemma, x.PartOfSpeech }).IsUnique();

            entity.HasMany(x => x.Translations)
                .WithOne()
                .HasForeignKey(t => t.LexemeId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.LessonLinks)
                .WithOne()
                .HasForeignKey(ll => ll.LexemeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LexemeTranslation>(entity =>
        {
            entity.ToTable("LexemeTranslations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.InstructionLocale).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.Translation).HasMaxLength(VocabularyLimits.TranslationMaxLength).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(VocabularyLimits.NotesMaxLength);
            entity.HasIndex(x => new { x.LexemeId, x.InstructionLocale }).IsUnique();
        });

        modelBuilder.Entity<LessonLexeme>(entity =>
        {
            entity.ToTable("LessonLexemes");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ContextExample).HasMaxLength(VocabularyLimits.ExampleMaxLength).IsRequired();
            entity.HasIndex(x => new { x.LessonId, x.LexemeId }).IsUnique();
            entity.HasIndex(x => new { x.LessonId, x.Position });

            entity.HasOne<Lesson>()
                .WithMany()
                .HasForeignKey(x => x.LessonId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserWord>(entity =>
        {
            entity.ToTable("UserWords");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.Lemma).HasMaxLength(VocabularyLimits.LemmaMaxLength).IsRequired();
            entity.Property(x => x.Translation).HasMaxLength(VocabularyLimits.TranslationMaxLength).IsRequired();
            entity.Property(x => x.Example).HasMaxLength(VocabularyLimits.ExampleMaxLength).IsRequired();
            entity.Property(x => x.Topic).HasMaxLength(VocabularyLimits.TopicMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.PartOfSpeech).HasMaxLength(VocabularyLimits.PartOfSpeechMaxLength).IsRequired();
            entity.Property(x => x.PronunciationIpa).HasMaxLength(VocabularyLimits.PronunciationMaxLength);
            entity.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.SourceId).HasMaxLength(VocabularyLimits.SourceIdMaxLength);

            entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.UserId, x.LexemeId })
                .IsUnique()
                .HasFilter("[LexemeId] IS NOT NULL");

            entity.HasOne<Lexeme>()
                .WithMany()
                .HasForeignKey(x => x.LexemeId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(x => x.ReviewState)
                .WithOne()
                .HasForeignKey<UserWordReviewState>(rs => rs.UserWordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserWordReviewState>(entity =>
        {
            entity.ToTable("UserWordReviewStates");
            entity.HasKey(x => x.UserWordId);
            entity.Property(x => x.AlgorithmVersion).HasMaxLength(VocabularyLimits.AlgorithmVersionMaxLength).IsRequired();
            entity.Property(x => x.State).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.HasIndex(x => x.DueAtUtc);
        });

        modelBuilder.Entity<WordReviewEvent>(entity =>
        {
            entity.ToTable("WordReviewEvents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(ExerciseLimits.RequestIdMaxLength).IsRequired();
            entity.Property(x => x.Rating).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.AlgorithmVersion).HasMaxLength(VocabularyLimits.AlgorithmVersionMaxLength).IsRequired();
            entity.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
            entity.HasIndex(x => new { x.UserWordId, x.ReviewedAtUtc });

            entity.HasOne<UserWord>()
                .WithMany()
                .HasForeignKey(x => x.UserWordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserMistake>(entity =>
        {
            entity.ToTable("UserMistakes");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.PromptPreview).HasMaxLength(MistakeLimits.PromptPreviewMaxLength).IsRequired();
            entity.Property(x => x.ExpectedAnswer).HasMaxLength(MistakeLimits.AnswerPreviewMaxLength).IsRequired();
            entity.Property(x => x.LastSubmittedAnswer).HasMaxLength(MistakeLimits.AnswerPreviewMaxLength);

            entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.SourceType, x.SourceId }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.MasteredAtUtc, x.LastMistakeAtUtc });
        });

        modelBuilder.Entity<SpeechAudioAsset>(entity =>
        {
            entity.ToTable("SpeechAudioAssets");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Language).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Voice).HasMaxLength(128).IsRequired();
            entity.Property(x => x.NormalizedText).HasMaxLength(500).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(64).IsRequired();
            entity.Property(x => x.AudioData).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(64).IsRequired();

            entity.HasIndex(x => x.ContentHash).IsUnique();
        });

        modelBuilder.Entity<GrammarTopic>(entity =>
        {
            entity.ToTable("GrammarTopics");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(128).IsRequired();
            entity.Property(x => x.TitleUk).HasMaxLength(200).IsRequired();
            entity.Property(x => x.TitleEn).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(48).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.SummaryUk).HasMaxLength(500).IsRequired();
            entity.Property(x => x.SummaryEn).HasMaxLength(500).IsRequired();
            entity.Property(x => x.ExplanationUk).IsRequired();
            entity.Property(x => x.ExplanationEn).IsRequired();
            entity.Property(x => x.Formula).HasMaxLength(400);
            entity.Property(x => x.RulesJson).IsRequired();
            entity.Property(x => x.CommonMistakesJson).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();

            entity.HasIndex(x => new { x.TargetLanguage, x.Slug }).IsUnique();
            entity.HasIndex(x => new { x.TargetLanguage, x.Status, x.LevelCode, x.Category });

            entity.HasMany(x => x.Examples)
                .WithOne()
                .HasForeignKey(e => e.GrammarTopicId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.ExerciseLinks)
                .WithOne()
                .HasForeignKey(l => l.GrammarTopicId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GrammarExample>(entity =>
        {
            entity.ToTable("GrammarExamples");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetText).HasMaxLength(500).IsRequired();
            entity.Property(x => x.TranslationUk).HasMaxLength(500).IsRequired();
            entity.Property(x => x.TranslationEn).HasMaxLength(500).IsRequired();
            entity.Property(x => x.NoteUk).HasMaxLength(300);
            entity.Property(x => x.NoteEn).HasMaxLength(300);
            entity.HasIndex(x => new { x.GrammarTopicId, x.Position });
        });

        modelBuilder.Entity<GrammarExerciseLink>(entity =>
        {
            entity.ToTable("GrammarExerciseLinks");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.GrammarTopicId, x.ExerciseId }).IsUnique();
            entity.HasOne<Exercise>()
                .WithMany()
                .HasForeignKey(x => x.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AchievementDefinition>(entity =>
        {
            entity.ToTable("AchievementDefinitions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Icon).HasMaxLength(16).IsRequired();
            entity.Property(x => x.TitleUk).HasMaxLength(120).IsRequired();
            entity.Property(x => x.TitleEn).HasMaxLength(120).IsRequired();
            entity.Property(x => x.DescriptionUk).HasMaxLength(300).IsRequired();
            entity.Property(x => x.DescriptionEn).HasMaxLength(300).IsRequired();
            entity.Property(x => x.MetricKey).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<UserAchievement>(entity =>
        {
            entity.ToTable("UserAchievements");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.AchievementId }).IsUnique();
            entity.HasOne<AchievementDefinition>()
                .WithMany()
                .HasForeignKey(x => x.AchievementId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DailyChallenge>(entity =>
        {
            entity.ToTable("DailyChallenges");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
            entity.Property(x => x.TitleUk).HasMaxLength(120).IsRequired();
            entity.Property(x => x.TitleEn).HasMaxLength(120).IsRequired();
            entity.Property(x => x.DescriptionUk).HasMaxLength(300).IsRequired();
            entity.Property(x => x.DescriptionEn).HasMaxLength(300).IsRequired();
            entity.Property(x => x.MetricKey).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<UserDailyChallenge>(entity =>
        {
            entity.ToTable("UserDailyChallenges");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.ChallengeId, x.LocalDate }).IsUnique();
            entity.HasOne<DailyChallenge>()
                .WithMany()
                .HasForeignKey(x => x.ChallengeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RewardRuleVersion>(entity =>
        {
            entity.ToTable("RewardRuleVersions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Notes).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => x.Version).IsUnique();
        });

        modelBuilder.Entity<PlacementAttempt>(entity =>
        {
            entity.ToTable("PlacementAttempts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.CurrentBand).HasMaxLength(8).IsRequired();
            entity.Property(x => x.RecommendedLevel).HasMaxLength(8);
            entity.Property(x => x.Summary).HasMaxLength(1000);
            entity.Property(x => x.StrengthsJson).IsRequired();
            entity.Property(x => x.FocusAreasJson).IsRequired();
            entity.Property(x => x.BreakdownJson).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.Status, x.StartedAtUtc });

            entity.HasMany(x => x.Answers)
                .WithOne()
                .HasForeignKey(a => a.AttemptId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlacementAnswer>(entity =>
        {
            entity.ToTable("PlacementAnswers");
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.ResponseText).HasMaxLength(1200);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.QuestionId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.LevelBand).HasMaxLength(8).IsRequired();
            entity.Property(x => x.Skill).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.AttemptId, x.QuestionId }).IsUnique();
        });

        modelBuilder.Entity<LessonRevision>(entity =>
        {
            entity.ToTable("LessonRevisions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(ValidationLimits.TitleMaxLength).IsRequired();
            entity.Property(x => x.Summary).HasMaxLength(ValidationLimits.SummaryMaxLength).IsRequired();
            entity.Property(x => x.TheoryText).IsRequired();
            entity.Property(x => x.ExamplesText).IsRequired();
            entity.Property(x => x.ChangeSummary).HasMaxLength(500);

            entity.HasOne<Lesson>()
                .WithMany()
                .HasForeignKey(x => x.LessonId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => new { x.LessonId, x.RevisionNumber }).IsUnique();
        });

        modelBuilder.Entity<MediaAsset>(entity =>
        {
            entity.ToTable("MediaAssets");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.StorageKey).HasMaxLength(512).IsRequired();
            entity.Property(x => x.PublicUrl).HasMaxLength(512).IsRequired();
            entity.Property(x => x.FileName).HasMaxLength(256).IsRequired();
            entity.Property(x => x.MimeType).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.AltText).HasMaxLength(500);
            entity.Property(x => x.Language).HasMaxLength(ContentLimits.LanguageCodeMaxLength);
            entity.Property(x => x.ScanStatus).HasConversion<string>().HasMaxLength(24).IsRequired();

            entity.HasIndex(x => x.Sha256);
            entity.HasIndex(x => new { x.Kind, x.CreatedAtUtc });
        });

        modelBuilder.Entity<ContentImportJob>(entity =>
        {
            entity.ToTable("ContentImportJobs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Kind).HasMaxLength(64).IsRequired();
            entity.Property(x => x.AdapterName).HasMaxLength(64).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.SummaryReportJson).IsRequired();

            entity.HasIndex(x => x.CreatedAtUtc);
        });

        modelBuilder.Entity<ContentIssueReport>(entity =>
        {
            entity.ToTable("ContentIssueReports");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.ResolutionNote).HasMaxLength(1000);

            entity.HasIndex(x => new { x.Status, x.CreatedAtUtc });
            entity.HasIndex(x => x.LessonId);
        });

        modelBuilder.Entity<CustomBlockTemplate>(entity =>
        {
            entity.ToTable("CustomBlockTemplates");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(32).IsRequired();
            entity.Property(x => x.IconName).HasMaxLength(48).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(ContentLimits.LanguageCodeMaxLength);
            entity.Property(x => x.BlockJson).IsRequired();

            entity.HasIndex(x => new { x.TargetLanguage, x.Category });
            entity.HasIndex(x => x.CreatedAtUtc);
        });

        modelBuilder.Entity<ContentCategory>(entity =>
        {
            entity.ToTable("ContentCategories");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(400).IsRequired();
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<ContentTag>(entity =>
        {
            entity.ToTable("ContentTags");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(60).IsRequired();
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<ContentTagLink>(entity =>
        {
            entity.ToTable("ContentTagLinks");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EntityType).HasMaxLength(24).IsRequired();
            entity.HasIndex(x => new { x.EntityType, x.EntityId, x.TagId }).IsUnique();
        });

        modelBuilder.Entity<ContentCategoryLink>(entity =>
        {
            entity.ToTable("ContentCategoryLinks");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.CourseId).IsUnique();
        });

        modelBuilder.Entity<LocalizedText>(entity =>
        {
            entity.ToTable("LocalizedTexts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EntityType).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Field).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Locale).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Value).HasMaxLength(2000).IsRequired();
            entity.HasIndex(x => new { x.EntityType, x.EntityId, x.Field, x.Locale }).IsUnique();
        });

        modelBuilder.Entity<Team>(entity =>
        {
            entity.ToTable("Teams");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(16).IsRequired();
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => x.OwnerUserId);
        });

        modelBuilder.Entity<TeamMember>(entity =>
        {
            entity.ToTable("TeamMembers");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(24).IsRequired();
            entity.HasIndex(x => new { x.TeamId, x.UserId }).IsUnique().HasFilter("[RemovedAtUtc] IS NULL");
            entity.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<TeamInvitation>(entity =>
        {
            entity.ToTable("TeamInvitations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).HasMaxLength(256).IsRequired();
            entity.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => x.TeamId);
        });

        modelBuilder.Entity<OfflineSyncEvent>(entity =>
        {
            entity.ToTable("OfflineSyncEvents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ClientEventId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Kind).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(400);
            entity.HasIndex(x => new { x.UserId, x.ClientEventId }).IsUnique();
            entity.HasIndex(x => x.ProcessedAtUtc);
        });

        modelBuilder.Entity<TeamCourseAssignment>(entity =>
        {
            entity.ToTable("TeamCourseAssignments");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TeamId, x.CourseId }).IsUnique();
        });

        modelBuilder.Entity<LeaderboardOptIn>(entity =>
        {
            entity.ToTable("LeaderboardOptIns");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage).HasMaxLength(16).IsRequired();
            entity.Property(x => x.PublicAlias).HasMaxLength(60).IsRequired();
            entity.HasIndex(x => new { x.UserId, x.TargetLanguage }).IsUnique();
        });

        modelBuilder.Entity<GroupChallenge>(entity =>
        {
            entity.ToTable("GroupChallenges");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Metric).HasMaxLength(24).IsRequired();
            entity.HasIndex(x => x.TeamId);
        });

        modelBuilder.Entity<OfflineSyncEvent>(entity =>
        {
            entity.ToTable("OfflineSyncEvents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ClientEventId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Kind).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(400);
            entity.HasIndex(x => new { x.UserId, x.ClientEventId }).IsUnique();
            entity.HasIndex(x => x.ProcessedAtUtc);
        });

        modelBuilder.Entity<DeletionReceipt>().ToTable("DeletionReceipts").HasKey(x => x.Id);
        modelBuilder.ConfigureOutboxTables(ContentSchema.Name);
    }
}

public sealed class ContentDbContextFactory : IDesignTimeDbContextFactory<ContentDbContext>
{
    public ContentDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ContentDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("LANGLAB_CONNECTION_STRING")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name));

        return new ContentDbContext(optionsBuilder.Options);
    }
}
