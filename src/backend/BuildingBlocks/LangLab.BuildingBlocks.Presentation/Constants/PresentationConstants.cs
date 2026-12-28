namespace LangLab.BuildingBlocks.Presentation.Constants;

public static class ApiRoutes
{
    public const string HealthLive = "/health/live";
    public const string HealthReady = "/health/ready";
    public const string OpenApiDocument = "/openapi/v1.json";
    public const string ApiPrefix = "/api";
}

public static class ApiTags
{
    public const string Health = "Health";
    public const string Languages = "Languages";
    public const string Auth = "Auth";
    public const string Profile = "Profile";
    public const string Catalog = "Catalog";
    public const string Progress = "Progress";
    public const string Practice = "Practice";
    public const string LearningPath = "LearningPath";
    public const string Vocabulary = "Vocabulary";
    public const string Grammar = "Grammar";
    public const string Gamification = "Gamification";
    public const string Placement = "Placement";
    public const string Ai = "Ai";
    public const string Speech = "Speech";
    public const string AdminCourses = "AdminCourses";
    public const string AdminExercises = "AdminExercises";
    public const string AdminLexemes = "AdminLexemes";
    public const string AdminUsers = "AdminUsers";
    public const string AdminAnalytics = "AdminAnalytics";
    public const string AdminAi = "AdminAi";
    public const string AdminMedia = "AdminMedia";
    public const string AdminContentOps = "AdminContentOps";
    public const string Billing = "Billing";
    public const string Notifications = "Notifications";
    public const string PublicDemo = "PublicDemo";
    public const string Teams = "Teams";
    public const string Community = "Community";
}

public static class HealthStatusValues
{
    public const string Healthy = "Healthy";
    public const string Degraded = "Degraded";
    public const string Unhealthy = "Unhealthy";
    public const string Unavailable = "Unavailable";
    public const string Disabled = "Disabled";
    public const string Unconfigured = "Unconfigured";
    public const string Configured = "Configured";
    public const string DatabaseCheckName = "sqlserver";
    public const string ReadyTag = "ready";
}

public static class ApiHeaders
{
    public const string TraceId = "X-Trace-Id";
    public const string RetryAfter = "Retry-After";
    public const string AcceptLanguage = "Accept-Language";
    public const string IdempotencyKey = "Idempotency-Key";
}

public static class RateLimitPolicies
{
    public const string PublicAuth = "public-auth";
    public const string PublicDemo = "public-demo";
    public const string SectionName = "RateLimiting";
    public const int DefaultAuthPermitLimit = 20;
    public const int DefaultAuthWindowSeconds = 60;
    public const int DefaultDemoPermitLimit = 10;
    public const int DefaultDemoWindowSeconds = 600;
    public const int DefaultSegmentsPerWindow = 4;
}

public static class ProblemDetailsConstants
{
    public const string ContentType = "application/problem+json";
    public const string TraceIdExtension = "traceId";
    public const string CodeExtension = "code";
    public const string ErrorsExtension = "errors";

    public const string ValidationType = "https://langlab.eu/problems/validation-error";
    public const string UnauthorizedType = "https://langlab.eu/problems/unauthorized";
    public const string ForbiddenType = "https://langlab.eu/problems/forbidden";
    public const string NotFoundType = "https://langlab.eu/problems/not-found";
    public const string ConflictType = "https://langlab.eu/problems/conflict";
    public const string RateLimitedType = "https://langlab.eu/problems/too-many-requests";
    public const string BadGatewayType = "https://langlab.eu/problems/bad-gateway";
    public const string UnavailableType = "https://langlab.eu/problems/service-unavailable";
    public const string GatewayTimeoutType = "https://langlab.eu/problems/gateway-timeout";
    public const string ServerErrorType = "https://langlab.eu/problems/internal-error";

    public const string ValidationTitle = "Validation error";
    public const string UnauthorizedTitle = "Unauthorized";
    public const string ForbiddenTitle = "Forbidden";
    public const string NotFoundTitle = "Resource not found";
    public const string ConflictTitle = "Conflict";
    public const string RateLimitedTitle = "Too many requests";
    public const string BadGatewayTitle = "Invalid upstream response";
    public const string UnavailableTitle = "Service unavailable";
    public const string GatewayTimeoutTitle = "Gateway timeout";
    public const string ServerErrorTitle = "Internal server error";
}
