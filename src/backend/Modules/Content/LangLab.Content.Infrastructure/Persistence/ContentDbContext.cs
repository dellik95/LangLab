using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;
using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Leaderboards;
using LangLab.Content.Domain.Offline;
using LangLab.Content.Domain.Taxonomy;
using LangLab.Content.Domain.Teams;
using LangLab.Content.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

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

    // A save with no study or reward is retained only for event replay detection.
    internal IQueryable<LearningActivity> StudyActivities =>
        LearningActivities.AsNoTracking().Where(a => a.Kind != LearningActivityKind.ProgressSaved);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ContentSchema.Name);

        modelBuilder.ApplyConfiguration(new LanguageConfiguration());
        modelBuilder.ApplyConfiguration(new CourseConfiguration());
        modelBuilder.ApplyConfiguration(new CourseModuleConfiguration());
        modelBuilder.ApplyConfiguration(new LessonConfiguration());
        modelBuilder.ApplyConfiguration(new LessonProgressConfiguration());
        modelBuilder.ApplyConfiguration(new LearningActivityConfiguration());
        modelBuilder.ApplyConfiguration(new XpTransactionConfiguration());
        modelBuilder.ApplyConfiguration(new UserLanguageStatsConfiguration());
        modelBuilder.ApplyConfiguration(new ImportMapConfiguration());
        modelBuilder.ApplyConfiguration(new ExerciseConfiguration());
        modelBuilder.ApplyConfiguration(new ExerciseOptionConfiguration());
        modelBuilder.ApplyConfiguration(new LessonExerciseConfiguration());
        modelBuilder.ApplyConfiguration(new ExerciseSessionConfiguration());
        modelBuilder.ApplyConfiguration(new ExerciseSessionItemConfiguration());
        modelBuilder.ApplyConfiguration(new ExerciseAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new CourseEnrollmentConfiguration());
        modelBuilder.ApplyConfiguration(new LexemeConfiguration());
        modelBuilder.ApplyConfiguration(new LexemeTranslationConfiguration());
        modelBuilder.ApplyConfiguration(new LessonLexemeConfiguration());
        modelBuilder.ApplyConfiguration(new UserWordConfiguration());
        modelBuilder.ApplyConfiguration(new UserWordReviewStateConfiguration());
        modelBuilder.ApplyConfiguration(new WordReviewEventConfiguration());
        modelBuilder.ApplyConfiguration(new UserMistakeConfiguration());
        modelBuilder.ApplyConfiguration(new SpeechAudioAssetConfiguration());
        modelBuilder.ApplyConfiguration(new SpeechGenerationConfiguration());
        modelBuilder.ApplyConfiguration(new GrammarTopicConfiguration());
        modelBuilder.ApplyConfiguration(new GrammarExampleConfiguration());
        modelBuilder.ApplyConfiguration(new GrammarExerciseLinkConfiguration());
        modelBuilder.ApplyConfiguration(new AchievementDefinitionConfiguration());
        modelBuilder.ApplyConfiguration(new UserAchievementConfiguration());
        modelBuilder.ApplyConfiguration(new DailyChallengeConfiguration());
        modelBuilder.ApplyConfiguration(new UserDailyChallengeConfiguration());
        modelBuilder.ApplyConfiguration(new RewardRuleVersionConfiguration());
        modelBuilder.ApplyConfiguration(new PlacementAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new PlacementAnswerConfiguration());
        modelBuilder.ApplyConfiguration(new LessonRevisionConfiguration());
        modelBuilder.ApplyConfiguration(new MediaAssetConfiguration());
        modelBuilder.ApplyConfiguration(new ContentImportJobConfiguration());
        modelBuilder.ApplyConfiguration(new ContentIssueReportConfiguration());
        modelBuilder.ApplyConfiguration(new CustomBlockTemplateConfiguration());
        modelBuilder.ApplyConfiguration(new ContentCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new ContentTagConfiguration());
        modelBuilder.ApplyConfiguration(new ContentTagLinkConfiguration());
        modelBuilder.ApplyConfiguration(new ContentCategoryLinkConfiguration());
        modelBuilder.ApplyConfiguration(new LocalizedTextConfiguration());
        modelBuilder.ApplyConfiguration(new TeamConfiguration());
        modelBuilder.ApplyConfiguration(new TeamMemberConfiguration());
        modelBuilder.ApplyConfiguration(new TeamInvitationConfiguration());
        modelBuilder.ApplyConfiguration(new OfflineSyncEventConfiguration());
        modelBuilder.ApplyConfiguration(new TeamCourseAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new LeaderboardOptInConfiguration());
        modelBuilder.ApplyConfiguration(new GroupChallengeConfiguration());
        modelBuilder.ApplyConfiguration(new DeletionReceiptConfiguration());
        modelBuilder.ConfigureOutboxTables(ContentSchema.Name);
    }
}
