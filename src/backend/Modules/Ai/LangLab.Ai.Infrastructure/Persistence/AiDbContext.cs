using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class AiDbContext(DbContextOptions<AiDbContext> options) : DbContext(options)
{
    public DbSet<AgentVersion> AgentVersions => Set<AgentVersion>();
    public DbSet<AgentEvalRun> AgentEvalRuns => Set<AgentEvalRun>();
    public DbSet<AiQuota> AiQuotas => Set<AiQuota>();
    public DbSet<UsageReservation> UsageReservations => Set<UsageReservation>();
    public DbSet<AiExecutionLog> AiExecutionLogs => Set<AiExecutionLog>();
    public DbSet<TranslationEntry> TranslationEntries => Set<TranslationEntry>();
    public DbSet<AiSafetyReport> AiSafetyReports => Set<AiSafetyReport>();
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    public DbSet<GenerationJob> GenerationJobs => Set<GenerationJob>();
    public DbSet<GeneratedExercise> GeneratedExercises => Set<GeneratedExercise>();
    public DbSet<RoleplaySession> RoleplaySessions => Set<RoleplaySession>();
    public DbSet<WritingReview> WritingReviews => Set<WritingReview>();
    public DbSet<StudyPlan> StudyPlans => Set<StudyPlan>();
    public DbSet<StudyPlanItem> StudyPlanItems => Set<StudyPlanItem>();
    public DbSet<SpeechAttempt> SpeechAttempts => Set<SpeechAttempt>();
    public DbSet<KnowledgeChunk> KnowledgeChunks => Set<KnowledgeChunk>();
    public DbSet<AgentWorkflowRun> AgentWorkflowRuns => Set<AgentWorkflowRun>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(AiSchema.Name);

        modelBuilder.Entity<AgentVersion>(entity =>
        {
            entity.ToTable("AgentVersions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(AiLimits.ProviderMaxLength).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
            entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
            entity.Property(x => x.SchemaVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
            entity.Property(x => x.SystemPromptTemplate).IsRequired();
            entity.Property(x => x.EnabledToolsJson).IsRequired();
            entity.Property(x => x.LanguageOverridesJson).IsRequired().HasDefaultValue("{}");
            entity.Property(x => x.IsEnabled).HasDefaultValue(true);
            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(24)
                .HasDefaultValue(LangLab.Ai.Domain.Enums.AgentVersionStatus.Published)
                .HasSentinel((LangLab.Ai.Domain.Enums.AgentVersionStatus)(-1))
                .IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.EvalStatus)
                .HasConversion<string>()
                .HasMaxLength(24)
                .HasDefaultValue(LangLab.Ai.Domain.Enums.AgentEvalStatus.Passed)
                .HasSentinel((LangLab.Ai.Domain.Enums.AgentEvalStatus)(-1))
                .IsRequired();
            entity.Property(x => x.InputPricePer1kTokensUsd).HasPrecision(10, 6);
            entity.Property(x => x.OutputPricePer1kTokensUsd).HasPrecision(10, 6);

            entity.HasIndex(x => new { x.AgentKey, x.Version }).IsUnique();
            entity.HasIndex(x => new { x.AgentKey, x.IsActive });
            entity.HasIndex(x => new { x.AgentKey, x.Status });
        });

        modelBuilder.Entity<AgentEvalRun>(entity =>
        {
            entity.ToTable("AgentEvalRuns");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.DetailsJson).IsRequired();

            entity.HasOne<AgentVersion>()
                .WithMany()
                .HasForeignKey(x => x.AgentVersionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => new { x.AgentVersionId, x.ExecutedAtUtc });
            entity.HasIndex(x => new { x.AgentKey, x.ExecutedAtUtc });
        });

        modelBuilder.Entity<AiQuota>(entity =>
        {
            entity.ToTable("AiQuotas");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.PeriodKey).HasMaxLength(AiLimits.BucketMaxLength).IsRequired();
            entity.Property(x => x.MonthlySpendCapUsd).HasPrecision(10, 4);
            entity.Property(x => x.SpentUsd).HasPrecision(10, 6);
            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => new { x.UserId, x.AgentKey, x.PeriodKey }).IsUnique();
        });

        modelBuilder.Entity<UsageReservation>(entity =>
        {
            entity.ToTable("UsageReservations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.Bucket).HasMaxLength(AiLimits.BucketMaxLength).IsRequired();
            entity.Property(x => x.State).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.AgentKey, x.Bucket });
        });

        modelBuilder.Entity<AiExecutionLog>(entity =>
        {
            entity.ToTable("AiExecutionLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(AiLimits.ProviderMaxLength).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
            entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.CostUsd).HasPrecision(10, 6);
            entity.Property(x => x.Currency).HasMaxLength(AiLimits.CurrencyMaxLength).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.ErrorCode).HasMaxLength(AiLimits.ErrorCodeMaxLength);
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.CreatedAtUtc, x.AgentKey, x.TargetLanguage })
                .IncludeProperties(x => new { x.InputTokens, x.OutputTokens, x.DurationMs, x.CostUsd });
            entity.HasIndex(x => x.TraceId);
        });

        modelBuilder.Entity<TranslationAttempt>(entity =>
        {
            entity.HasIndex(x => new { x.Provider, x.StartedAtUtc });
            entity.Property(x => x.Provider).HasMaxLength(32);
            entity.Property(x => x.CostUsd).HasPrecision(18, 8);
        });

        modelBuilder.Entity<TranslationProviderSettings>(entity =>
        {
            entity.HasKey(x => x.Name);
            entity.Property(x => x.PricePerMillion).HasPrecision(12, 4);
            entity.HasData(
                new TranslationProviderSettings { Name = "Azure", Priority = 1, MonthlyCharacterLimit = 2000000 },
                new TranslationProviderSettings { Name = "Google", Priority = 2 },
                new TranslationProviderSettings { Name = "AI", Priority = 3 });
        });

        modelBuilder.Entity<TranslationEntry>(entity =>
        {
            entity.ToTable("TranslationEntries");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
            entity.Property(x => x.SourceLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.HasIndex(x => new { x.UserId, x.IdentityKey }).IsUnique();
            entity.Property(x => x.IdentityKey).HasMaxLength(64).IsUnicode(false);
            entity.Property(x => x.GenerationCostUsd).HasPrecision(18, 8);
            entity.Property(x => x.Revision).IsConcurrencyToken();
            entity.Property(x => x.ChangeHistoryJson).HasDefaultValue("[]");
            entity.Property(x => x.SourceText).HasMaxLength(AiLimits.TranslationTextMaxLength).IsRequired();
            entity.Property(x => x.TranslatedText).HasMaxLength(AiLimits.TranslationOutputMaxLength).IsRequired();
            entity.Property(x => x.ExplanationJson).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.UserId, x.RequestId });
        });

        modelBuilder.Entity<AiSafetyReport>(entity =>
        {
            entity.ToTable("AiSafetyReports");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(AiLimits.ReportReasonMaxLength).IsRequired();
            entity.Property(x => x.Snippet).HasMaxLength(AiLimits.ReportSnippetMaxLength);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.ResolutionNote).HasMaxLength(1000);

            entity.HasIndex(x => x.TraceId);
            entity.HasIndex(x => x.CreatedAtUtc);
        });

        modelBuilder.Entity<AiConversation>(entity =>
        {
            entity.ToTable("AiConversations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.Mode).HasMaxLength(AiLimits.TutorModeMaxLength).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(AiLimits.TutorTitleMaxLength).IsRequired();
            entity.Property(x => x.LastMessagePreview).HasMaxLength(200);

            entity.HasMany(x => x.Messages)
                .WithOne()
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(x => x.Messages).UsePropertyAccessMode(PropertyAccessMode.Field);

            entity.HasIndex(x => new { x.OwnerId, x.UpdatedAtUtc });
        });

        modelBuilder.Entity<AiMessage>(entity =>
        {
            entity.ToTable("AiMessages");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.State).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.Content).IsRequired();
            entity.Property(x => x.ClientMessageId).HasMaxLength(AiLimits.RequestIdMaxLength);
            entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength);
            entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength);
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength);
            entity.Property(x => x.ErrorCode).HasMaxLength(AiLimits.ErrorCodeMaxLength);

            entity.HasIndex(x => new { x.ConversationId, x.Sequence }).IsUnique();
            entity.HasIndex(x => new { x.ConversationId, x.ClientMessageId })
                .IsUnique()
                .HasFilter("[ClientMessageId] IS NOT NULL");
        });

        modelBuilder.Entity<GenerationJob>(entity =>
        {
            entity.ToTable("GenerationJobs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.Topic).HasMaxLength(AiLimits.ExerciseTopicMaxLength).IsRequired();
            entity.Property(x => x.ExerciseType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength);
            entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength);
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength);
            entity.Property(x => x.ErrorCode).HasMaxLength(AiLimits.ErrorCodeMaxLength);
            entity.Property(x => x.StartRequestKey).HasMaxLength(AiLimits.RequestIdMaxLength);

            entity.HasMany(x => x.Exercises)
                .WithOne()
                .HasForeignKey(e => e.JobId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(x => x.Exercises).UsePropertyAccessMode(PropertyAccessMode.Field);

            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
        });

        modelBuilder.Entity<GeneratedExercise>(entity =>
        {
            entity.ToTable("GeneratedExercises");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ExerciseType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Difficulty).HasMaxLength(24).IsRequired();
            entity.Property(x => x.AccentPolicy).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Direction).HasMaxLength(32);
            entity.Property(x => x.Topic).HasMaxLength(AiLimits.ExerciseTopicMaxLength).IsRequired();
            entity.Property(x => x.Prompt).IsRequired();
            entity.Property(x => x.Explanation).IsRequired();
            entity.Property(x => x.PayloadJson).IsRequired();
            entity.Property(x => x.AnswerKeyJson).IsRequired();
            entity.Property(x => x.AiAuthorAttribution).HasMaxLength(128).IsRequired();
            entity.Property(x => x.ReviewStatus).HasConversion<string>().HasMaxLength(32).IsRequired();

            entity.HasIndex(x => new { x.JobId, x.Position }).IsUnique();
        });

        modelBuilder.Entity<RoleplaySession>(entity =>
        {
            entity.ToTable("RoleplaySessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ScenarioId).HasMaxLength(AiLimits.ScenarioIdMaxLength).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.CompletedMissionsJson).IsRequired();

            entity.HasIndex(x => new { x.OwnerUserId, x.UpdatedAtUtc });
            entity.HasIndex(x => x.ConversationId).IsUnique();
        });

        modelBuilder.Entity<WritingReview>(entity =>
        {
            entity.ToTable("WritingReviews");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.WritingType).HasMaxLength(AiLimits.WritingTypeMaxLength).IsRequired();
            entity.Property(x => x.SourceText).IsRequired();
            entity.Property(x => x.CorrectedText).IsRequired();
            entity.Property(x => x.SummaryFeedback).IsRequired();
            entity.Property(x => x.AnnotationsJson).IsRequired();
            entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasIndex(x => new { x.OwnerUserId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<StudyPlan>(entity =>
        {
            entity.ToTable("StudyPlans");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.State).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.Rationale).IsRequired();
            entity.Property(x => x.SourceSnapshotJson).IsRequired();
            entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(i => i.StudyPlanId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => new { x.OwnerUserId, x.TargetLanguage, x.Version }).IsUnique();
            entity.HasIndex(x => new { x.OwnerUserId, x.TargetLanguage, x.State });
        });

        modelBuilder.Entity<StudyPlanItem>(entity =>
        {
            entity.ToTable("StudyPlanItems");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ActivityType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.RoutePath).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();

            entity.HasIndex(x => new { x.StudyPlanId, x.DayIndex, x.Position }).IsUnique();
        });

        modelBuilder.Entity<SpeechAttempt>(entity =>
        {
            entity.ToTable("SpeechAttempts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.PromptId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ExpectedText).HasMaxLength(500).IsRequired();
            entity.Property(x => x.AudioContentType).HasMaxLength(64);
            entity.Property(x => x.Transcript).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.SummaryFeedback).IsRequired();
            entity.Property(x => x.FeedbackJson).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasIndex(x => new { x.OwnerUserId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.ExpiresAtUtc, x.AudioDeletedAtUtc });
        });

        modelBuilder.Entity<KnowledgeChunk>(entity =>
        {
            entity.ToTable("KnowledgeChunks");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.Visibility).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(300).IsRequired();
            entity.Property(x => x.ContentText).IsRequired();
            entity.Property(x => x.TextHash).HasMaxLength(64).IsRequired();
            entity.Property(x => x.EmbeddingModel).HasMaxLength(64).IsRequired();
            entity.Property(x => x.TokensJson).IsRequired();

            entity.HasIndex(x => new { x.TargetLanguage, x.IsActive, x.Visibility });
            entity.HasIndex(x => new { x.LessonId, x.IsActive });
            entity.HasIndex(x => x.TextHash);
        });

        modelBuilder.Entity<AgentWorkflowRun>(entity =>
        {
            entity.ToTable("AgentWorkflowRuns");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.WorkflowKind).HasMaxLength(64).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.StepsJson).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasIndex(x => x.TraceId);
        });

        modelBuilder.Entity<DeletionReceipt>().ToTable("DeletionReceipts").HasKey(x => x.Id);
        modelBuilder.ConfigureOutboxTables(AiSchema.Name);
    }
}

public sealed class AiDbContextFactory : IDesignTimeDbContextFactory<AiDbContext>
{
    public AiDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AiDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("LANGLAB_CONNECTION_STRING")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name));

        return new AiDbContext(optionsBuilder.Options);
    }
}
