using FluentValidation;
using LangLab.Content.Application.AdminCourses;
using LangLab.Content.Application.Catalog;
using LangLab.Content.Application.Languages;
using LangLab.Content.Application.Progress;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Content.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddContentApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<TargetLanguageValidator>();
        services.AddScoped<AdminCoursesHandler>();
        services.AddScoped<AdminModulesHandler>();
        services.AddScoped<AdminLessonsHandler>();
        services.AddScoped<PublicCatalogHandler>();
        services.AddScoped<LessonPlayerHandler>();
        services.AddScoped<StudentProgressHandler>();
        return services;
    }
}
