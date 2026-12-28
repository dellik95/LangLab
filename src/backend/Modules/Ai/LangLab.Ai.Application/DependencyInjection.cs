using LangLab.Ai.Application.Features.Roleplay.Sessions;
using LangLab.Ai.Application.Features.Roleplay.Summary;
using LangLab.Ai.Application.Features.Roleplay.Turns;
using LangLab.Content.Contracts;
using LangLab.Placement.Contracts;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Application.Features.CourseArchitect;
using LangLab.Ai.Application.Features.ExerciseGenerator;
using LangLab.Ai.Application.Features.Exercises;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Features.Placement;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Application.Features.Speaking;
using LangLab.Ai.Application.Features.StudyPlanner;
using LangLab.Ai.Application.Features.Tutor;
using LangLab.Ai.Application.Features.Workflows;
using LangLab.Ai.Application.Features.Writing;
using LangLab.Ai.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Ai.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAiApplication(this IServiceCollection services)
    {
        services.AddScoped<IPlacementAssessor, OnboardingPlacementAssessor>();
        services.AddSingleton<IAiAgentContractRegistry, AiAgentContractRegistry>();
        services.AddSingleton<PromptTemplateRenderer>();
        services.AddSingleton<IAiContentModerator, RuleBasedAiContentModerator>();
        services.AddScoped<IAgentRunner, AgentRunner>();
        services.AddScoped<IAiTranslatorAgent, AiTranslatorAgent>();
        services.AddScoped<GetAiQuotaQueryHandler>();
        services.AddScoped<ListConversationsQueryHandler>();
        services.AddScoped<CreateConversationCommandHandler>();
        services.AddScoped<GetConversationQueryHandler>();
        services.AddScoped<DeleteConversationCommandHandler>();
        services.AddScoped<SendMessageCommandHandler>();
        services.AddScoped<ListExerciseSetsQueryHandler>();
        services.AddScoped<GetExerciseSetQueryHandler>();
        services.AddScoped<GenerateExerciseSetCommandHandler>();
        services.AddScoped<StartPrivateSessionCommandHandler>();
        services.AddScoped<SubmitForEditorialReviewCommandHandler>();
        services.AddScoped<ListScenariosQueryHandler>();
        services.AddScoped<ListSessionsQueryHandler>();
        services.AddScoped<StartRoleplaySessionCommandHandler>();
        services.AddScoped<GetRoleplaySessionQueryHandler>();
        services.AddScoped<RoleplayTurnHandler>();
        services.AddScoped<RoleplaySummaryHandler>();
        services.AddScoped<ListWritingReviewsQueryHandler>();
        services.AddScoped<GetWritingReviewQueryHandler>();
        services.AddScoped<CreateWritingReviewCommandHandler>();
        services.AddScoped<GetCurrentStudyPlanQueryHandler>();
        services.AddScoped<GenerateStudyPlanCommandHandler>();
        services.AddScoped<AcceptStudyPlanCommandHandler>();
        services.AddScoped<ToggleStudyPlanItemCommandHandler>();
        services.AddScoped<ListSpeakingPromptsQueryHandler>();
        services.AddScoped<ListSpeakingAttemptsQueryHandler>();
        services.AddScoped<GetSpeakingAttemptQueryHandler>();
        services.AddScoped<CreateSpeakingAttemptCommandHandler>();
        services.AddScoped<GetSpeakingAudioQueryHandler>();
        services.AddScoped<DeleteSpeakingAudioCommandHandler>();
        services.AddScoped<AiSafetyReportHandler>();
        services.AddScoped<IAiExerciseGrader, AiExerciseGrader>();
        services.AddScoped<IAiCourseArchitect, AiCourseArchitectService>();
        services.AddScoped<AgentWorkflowCoordinator>();
        services.AddScoped<ListAgentsQueryHandler>();
        services.AddScoped<GetRuntimeConfigQueryHandler>();
        services.AddScoped<PullOllamaModelCommandHandler>();
        services.AddScoped<DeleteOllamaModelCommandHandler>();
        services.AddScoped<CreateAzureDeploymentCommandHandler>();
        services.AddScoped<SetDefaultAiModelCommandHandler>();
        services.AddScoped<GetAgentDetailQueryHandler>();
        services.AddScoped<CreateVersionCommandHandler>();
        services.AddScoped<UpdateDraftVersionCommandHandler>();
        services.AddScoped<ToggleAgentCommandHandler>();
        services.AddScoped<PublishVersionCommandHandler>();
        services.AddScoped<RollbackAgentCommandHandler>();
        services.AddScoped<RunPlaygroundCommandHandler>();
        services.AddScoped<EvaluateVersionCommandHandler>();
        services.AddScoped<GetUsageSummaryQueryHandler>();
        services.AddScoped<QueryLogsQueryHandler>();
        services.AddScoped<QuerySafetyReportsQueryHandler>();
        services.AddScoped<UpdateSafetyReportStatusCommandHandler>();
        return services;
    }
}
