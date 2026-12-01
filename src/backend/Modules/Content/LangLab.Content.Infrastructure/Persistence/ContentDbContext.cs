using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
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
