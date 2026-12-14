using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;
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
    [Fact]
    public async Task LookupUsesAiContractOnlyAfterLocalMiss()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var translator = new UnavailableTranslator();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", sql.GetConnectionString());
            builder.ConfigureServices(services => services.AddSingleton<IContextualTranslator>(translator));
        });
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
