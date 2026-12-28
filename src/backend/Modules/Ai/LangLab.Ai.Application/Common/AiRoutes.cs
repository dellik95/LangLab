namespace LangLab.Ai.Application.Common;

public static class AiRoutes
{
    public const string QuotaRoute = "/api/ai/quota";
    public const string ReportsRoute = "/api/ai/reports";

    public const string ConversationsRoute = "/api/ai/conversations";
    public const string ConversationByIdRoute = "/api/ai/conversations/{id:guid}";
    public const string ConversationMessagesRoute = "/api/ai/conversations/{id:guid}/messages";

    public const string ExerciseSetsRoute = "/api/ai/exercise-sets";
    public const string ExerciseSetByIdRoute = "/api/ai/exercise-sets/{id:guid}";
    public const string ExerciseSetStartRoute = "/api/ai/exercise-sets/{id:guid}/start";
    public const string ExerciseSetSubmitReviewRoute = "/api/ai/exercise-sets/{id:guid}/submit-review";

    public const string RoleplayScenariosRoute = "/api/ai/roleplays/scenarios";
    public const string RoleplaysRoute = "/api/ai/roleplays";
    public const string RoleplayByIdRoute = "/api/ai/roleplays/{id:guid}";
    public const string RoleplayMessagesRoute = "/api/ai/roleplays/{id:guid}/messages";
    public const string RoleplayFinishRoute = "/api/ai/roleplays/{id:guid}/finish";

    public const string WritingReviewsRoute = "/api/ai/writing-reviews";
    public const string WritingReviewByIdRoute = "/api/ai/writing-reviews/{id:guid}";

    public const string CurrentStudyPlanRoute = "/api/me/study-plans/current";
    public const string GenerateStudyPlanRoute = "/api/me/study-plans/generate";
    public const string AcceptStudyPlanRoute = "/api/me/study-plans/{id:guid}/accept";
    public const string ToggleStudyPlanItemRoute = "/api/me/study-plans/items/{itemId:guid}/toggle";

    public const string SpeakingPromptsRoute = "/api/ai/speech-attempts/prompts";
    public const string SpeechAttemptsRoute = "/api/ai/speech-attempts";
    public const string SpeechAttemptByIdRoute = "/api/ai/speech-attempts/{id:guid}";
    public const string SpeechAttemptAudioRoute = "/api/ai/speech-attempts/{id:guid}/audio";

    public const string ExplainAndPracticeWorkflowRoute = "/api/ai/workflows/explain-and-practice";

    public const string AgentsRoute = "/api/admin/ai/agents";
    public const string RuntimeRoute = "/api/admin/ai/runtime";
    public const string SetDefaultModelRoute = "/api/admin/ai/runtime/default-model";
    public const string PullOllamaModelRoute = "/api/admin/ai/models/ollama/pull";
    public const string DeleteOllamaModelRoute = "/api/admin/ai/models/ollama/{*model}";
    public const string CreateAzureDeploymentRoute = "/api/admin/ai/models/azure/deployments";
    public const string AgentDetailRoute = "/api/admin/ai/agents/{agentKey}";
    public const string AgentVersionsRoute = "/api/admin/ai/agents/{agentKey}/versions";
    public const string AgentVersionByIdRoute = "/api/admin/ai/agents/{agentKey}/versions/{versionId:guid}";
    public const string AgentToggleRoute = "/api/admin/ai/agents/{agentKey}/toggle";
    public const string AgentEvaluateRoute = "/api/admin/ai/agents/{agentKey}/versions/{versionId:guid}/evaluate";
    public const string AgentPublishRoute = "/api/admin/ai/agents/{agentKey}/versions/{versionId:guid}/publish";
    public const string AgentRollbackRoute = "/api/admin/ai/agents/{agentKey}/rollback";
    public const string PlaygroundRunRoute = "/api/admin/ai/playground/run";
    public const string UsageSummaryRoute = "/api/admin/ai/usage/summary";
    public const string ExecutionLogsRoute = "/api/admin/ai/logs";
    public const string SafetyReportsRoute = "/api/admin/ai/reports";
    public const string SafetyReportByIdRoute = "/api/admin/ai/reports/{reportId:guid}";
}
