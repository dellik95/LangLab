using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence.Configurations;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class AiDbContext(DbContextOptions<AiDbContext> options) : DbContext(options)
{
    public DbSet<AgentVersion> AgentVersions => Set<AgentVersion>();
    public DbSet<AgentEvalRun> AgentEvalRuns => Set<AgentEvalRun>();
    public DbSet<AiQuota> AiQuotas => Set<AiQuota>();
    public DbSet<UsageReservation> UsageReservations => Set<UsageReservation>();
    public DbSet<AiExecutionLog> AiExecutionLogs => Set<AiExecutionLog>();
    public DbSet<TranslationEntry> TranslationEntries => Set<TranslationEntry>();
    public DbSet<TranslationAdmissionState> TranslationAdmissionStates => Set<TranslationAdmissionState>();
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

        modelBuilder.ApplyConfiguration(new AgentVersionConfiguration());
        modelBuilder.ApplyConfiguration(new AgentEvalRunConfiguration());
        modelBuilder.ApplyConfiguration(new AiQuotaConfiguration());
        modelBuilder.ApplyConfiguration(new UsageReservationConfiguration());
        modelBuilder.ApplyConfiguration(new AiExecutionLogConfiguration());
        modelBuilder.ApplyConfiguration(new TranslationAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new TranslationGenerationConfiguration());
        modelBuilder.ApplyConfiguration(new TranslationProviderSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new TranslationAdmissionStateConfiguration());
        modelBuilder.ApplyConfiguration(new TranslationEntryConfiguration());
        modelBuilder.ApplyConfiguration(new AiSafetyReportConfiguration());
        modelBuilder.ApplyConfiguration(new AiConversationConfiguration());
        modelBuilder.ApplyConfiguration(new AiMessageConfiguration());
        modelBuilder.ApplyConfiguration(new GenerationJobConfiguration());
        modelBuilder.ApplyConfiguration(new GeneratedExerciseConfiguration());
        modelBuilder.ApplyConfiguration(new RoleplaySessionConfiguration());
        modelBuilder.ApplyConfiguration(new WritingReviewConfiguration());
        modelBuilder.ApplyConfiguration(new StudyPlanConfiguration());
        modelBuilder.ApplyConfiguration(new StudyPlanItemConfiguration());
        modelBuilder.ApplyConfiguration(new SpeechAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new KnowledgeChunkConfiguration());
        modelBuilder.ApplyConfiguration(new AgentWorkflowRunConfiguration());
        modelBuilder.ApplyConfiguration(new DeletionReceiptConfiguration());
        modelBuilder.ConfigureOutboxTables(AiSchema.Name);
        modelBuilder.ApplyConfiguration(new TranslationAuditSchedule());
    }
}
