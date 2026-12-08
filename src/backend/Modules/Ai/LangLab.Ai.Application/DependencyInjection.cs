using LangLab.Ai.Application.Roleplay.Sessions;
using LangLab.Ai.Application.Roleplay.Summary;
using LangLab.Ai.Application.Roleplay.Turns;
using LangLab.Content.Contracts;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Admin;
using LangLab.Ai.Application.CourseArchitect;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Exercises;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Placement;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Application.Roleplay;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Speaking;
using LangLab.Ai.Application.StudyPlanner;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Application.Workflows;
using LangLab.Ai.Application.Writing;
using LangLab.Ai.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Ai.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAiApplication(this IServiceCollection services)
    {
        services.AddScoped<IPlacementAssessor, OnboardingPlacementAssessor>();
        services.AddScoped<TranslationAdministrationHandler>();
        services.AddScoped<KnowledgeReindexHandler>();
        services.AddSingleton<PromptTemplateRenderer>();
        services.AddSingleton<IAiContentModerator, RuleBasedAiContentModerator>();
        services.AddScoped<IAgentRunner, AgentRunner>();
        services.AddScoped<ContextualTranslatorHandler>();
        services.AddScoped<IContextualTranslator>(sp => sp.GetRequiredService<ContextualTranslatorHandler>());
        services.AddScoped<AiTutorHandler>();
        services.AddScoped<ExerciseGeneratorHandler>();
        services.AddScoped<RoleplaySessionsHandler>();
        services.AddScoped<RoleplayTurnHandler>();
        services.AddScoped<RoleplaySummaryHandler>();
        services.AddScoped<AiWritingReviewHandler>();
        services.AddScoped<AiStudyPlanHandler>();
        services.AddScoped<AiSpeakingHandler>();
        services.AddScoped<AiPlacementHandler>();
        services.AddScoped<AiSafetyReportHandler>();
        services.AddScoped<IAiExerciseGrader, AiExerciseGrader>();
        services.AddScoped<IAiCourseArchitect, AiCourseArchitectService>();
        services.AddScoped<KnowledgeRetrievalService>();
        services.AddScoped<IKnowledgeIndexSynchronizer>(sp => sp.GetRequiredService<KnowledgeRetrievalService>());
        services.AddScoped<AgentWorkflowCoordinator>();
        services.AddScoped<AdminAiAgentsHandler>();
        services.AddScoped<AdminAiPlaygroundHandler>();
        services.AddScoped<AdminAiAnalyticsHandler>();
        return services;
    }
}
