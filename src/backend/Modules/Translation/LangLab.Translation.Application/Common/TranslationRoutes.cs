namespace LangLab.Translation.Application.Common;

public static class TranslationRoutes
{
    public const string TranslationsRoute = "/api/ai/translations";
    public const string MyTranslationsRoute = "/api/me/translations";
    public const string MyTranslationByIdRoute = "/api/me/translations/{id:guid}";
    public const string GuestTranslateRoute = "/api/public/demo/translate";
    public const string AdminTranslationsPrefix = "/api/admin/ai/translations";
}
