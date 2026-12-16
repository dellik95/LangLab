using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Application.Vocabulary.Lexemes;
using LangLab.Content.Application.Vocabulary.Lookup;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class LexemeLookupTests
{
    private static WebApplicationFactory<Program> CreateApp(MsSqlContainer sql, UnavailableTranslator translator) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", sql.GetConnectionString());
            builder.ConfigureServices(services => services.AddSingleton<IContextualTranslator>(translator));
        });

    [Fact]
    public async Task LookupUsesAiContractOnlyAfterLocalMiss()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var translator = new UnavailableTranslator();
        await using var app = CreateApp(sql, translator);
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<ContentDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
        var catalog = services.GetRequiredService<CreateAdminLexemeCommandHandler>();
        var created = await catalog.HandleAsync(new("es", "casa", "noun", "A1", "будинок", "house"));
        Assert.IsType<AdminLexemeDto>(created.Value);

        var user = Guid.NewGuid();
        var lookup = services.GetRequiredService<LexemeLookupHandler>();
        var invalid = await lookup.HandleAsync(user, new("es", " ", null, null, null), "uk", "invalid", default);
        Assert.Equal(LookupRequest.InvalidTermCode, Assert.IsType<DomainFailure>(invalid.Value).GetCode());
        var local = await lookup.HandleAsync(user, new("es", "casa", null, null, null), "uk", "local", default);
        Assert.Equal("будинок", Assert.IsType<LexemeLookupDto>(local.Value).Translation);
        Assert.Empty(translator.Requests);

        var missing = await lookup.HandleAsync(user, new("es", "desconocido", null, null, "en"), "uk", "miss", default);
        Assert.Equal("translator.unavailable", Assert.IsType<DomainFailure>(missing.Value).GetCode());
        var call = Assert.Single(translator.Requests);
        Assert.Equal(("desconocido", "es", "en", false), call);
    }

    [Fact]
    public async Task PublishedCardsUseExactLocalizedLessonTextBeforeAi()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var translator = new UnavailableTranslator();
        await using var app = CreateApp(sql, translator);
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ContentDbContext>();
        await db.Database.MigrateAsync();
        await services.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();

        const string phrase = "¿Qué tal? — Muy bien, gracias. ¿Y tú?";
        const string uk = "Як справи? — Дуже добре, дякую. А ти?";
        const string en = "How are you? — Very well, thanks. And you?";
        const string content = $$$"""
            {
              "schema":"langlab.handbook.v1",
              "sections":[{"blocks":[{"examples":[{"target":"{{{phrase}}}","translation":"{{{uk}}}","ipa":"ke tal"}]}],
                           "letters":[{"word":"avión","translation":"літак"}]}],
              "reviewLists":[{"items":[{"term":"saludo","meaning":"вітання"}]}],
              "localizations":{"en":{"sections":[{"blocks":[{"examples":[{"target":"{{{phrase}}}","translation":"{{{en}}}"}]}]}]}},
              "quiz":[{"target":"respuesta","translation":"відповідь"}]
            }
            """;
        var course = (Course)Course.Create((Slug)Slug.Create("spanish-a1").Value!, LanguageCode.FromTrusted("es"),
            "uk", (Level)Level.Create(DefaultLocales.CefrScale, "A1").Value!, "Spanish", "Beginner").Value!;
        var module = (CourseModule)CourseModule.Create(course.Id, "Greetings", "", 1).Value!;
        var lesson = (Lesson)Lesson.Create(module.Id, (Slug)Slug.Create("hello").Value!, "Hello", "", "", "", 1,
            contentJson: content).Value!;
        module.Update(module.Title, "", PublicationStatus.Published, module.Version);
        course.Publish(true, course.Version);
        db.AddRange(course, module, lesson);
        await db.SaveChangesAsync();

        var lookup = services.GetRequiredService<LexemeLookupHandler>();
        var user = Guid.NewGuid();
        Task<Outcome<LexemeLookupDto>> Lookup(string term, string locale, string language = "es") =>
            lookup.HandleAsync(user, new(language, term, term, lesson.Id, locale), "uk", "lookup", default);

        Assert.IsType<DomainFailure>((await Lookup(phrase, "uk")).Value);
        Assert.Single(translator.Requests);
        lesson.Update(lesson.Title, "", "", "", 1, PublicationStatus.Published, lesson.Version);
        await db.SaveChangesAsync();

        var card = Assert.IsType<LexemeLookupDto>((await Lookup(phrase, "uk")).Value);
        Assert.Equal((uk, "Lesson", "phrase", "ke tal"), (card.Translation, card.Source, card.PartOfSpeech, card.PronunciationIpa));
        Assert.Equal(en, Assert.IsType<LexemeLookupDto>((await Lookup(phrase, "en")).Value).Translation);
        Assert.Equal("вітання", Assert.IsType<LexemeLookupDto>((await Lookup("saludo", "uk")).Value).Translation);
        Assert.Equal("літак", Assert.IsType<LexemeLookupDto>((await Lookup("avión", "uk")).Value).Translation);
        Assert.Single(translator.Requests);

        Assert.IsType<DomainFailure>((await Lookup("saludo", "en")).Value);
        Assert.IsType<DomainFailure>((await Lookup(phrase, "uk", "fr")).Value);
        Assert.IsType<DomainFailure>((await Lookup("respuesta", "uk")).Value);
        Assert.Equal(4, translator.Requests.Count);
    }

    private sealed class UnavailableTranslator : IContextualTranslator
    {
        public List<(string, string, string, bool)> Requests { get; } = [];

        public Task<Outcome<TranslationResultDto>> TranslateAsync(Guid userId, TranslateTextRequest request,
            string correlationId, CancellationToken cancellationToken = default, bool publishedLessonText = false)
        {
            Requests.Add((request.Text, request.SourceLanguage, request.TargetLanguage, publishedLessonText));
            DomainFailure unavailable = new UnexpectedFailure("translator.unavailable", "Unavailable");
            return Task.FromResult<Outcome<TranslationResultDto>>(unavailable);
        }
    }
}
