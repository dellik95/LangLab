using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Leaderboards;
using LangLab.Content.Domain.Teams;
using LangLab.Content.Infrastructure.Leaderboards;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class MigrationsIntegrationTests
{
    [Fact]
    public async Task Out_of_order_replies_stay_bound_to_their_own_request()
    {
        var options = new DbContextOptionsBuilder<AiDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(_sqlContainer.GetConnectionString(),
            sql => sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name)).Options;
        await using var db = new AiDbContext(options);
        await db.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var conversation = AiConversation.Create(Guid.NewGuid(), "es", "uk", "A1", "tutor", "Test", now);
        var first = AiMessage.CreateUser(conversation.Id, 1, "First", "one", now);
        var second = AiMessage.CreateUser(conversation.Id, 2, "Second", "two", now);
        AiMessage Answer(AiMessage user, int sequence)
        {
            var answer = AiMessage.CreateAssistant(conversation.Id, sequence, user.Content, "{}", "v1", "test", "trace", now);
            answer.BindReply(user);
            user.MarkCompleted("trace");
            return answer;
        }
        db.AddRange(conversation, first, second, Answer(second, 3), Answer(first, 4));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var reader = new EfAiTutorRepository(db);
        Assert.Equal("First", (await reader.FindReplyAsync(first, default))!.Content);
        Assert.Equal("Second", (await reader.FindReplyAsync(second, default))!.Content);
        Assert.Equal([2, 3], (await reader.GetHistoryAsync(conversation.Id, 4, 2, default)).Select(m => m.Sequence));
    }

    [Fact]
    public async Task Team_ranking_uses_opt_in_and_only_the_current_membership_window()
    {
        var options = new DbContextOptionsBuilder<ContentDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(_sqlContainer.GetConnectionString(),
            sql => sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name)).Options;
        await using var db = new ContentDbContext(options);
        await db.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var user = Guid.NewGuid();
        var team = Team.Create(user, "Team", "es", 2, null, now);
        var member = TeamMember.Create(team.Id, user, "Member", "user@example.org", TeamRoles.Member, now);
        var pref = LeaderboardOptIn.Create(user, "es", true, "Member", now);
        db.AddRange(team, member, pref);
        foreach (var day in new[] { -1, 0, 1, 2 })
        {
            var at = now.AddDays(day);
            db.XpTransactions.Add(XpTransaction.Create(user, LanguageCode.FromTrusted("es"), XpEventType.LessonCompleted,
                10, $"test-{day}", DateOnly.FromDateTime(at.UtcDateTime), "UTC", at));
        }
        await db.SaveChangesAsync();
        var repo = new EfLeaderboardRepository(db);
        Task<IReadOnlyList<LangLab.Content.Application.Leaderboards.UserPeriodXpRow>> Rows() =>
            repo.QueryOptedInPeriodXpAsync("es", now.AddDays(-2), now.AddDays(2), team.Id, default);
        Assert.Equal(20, Assert.Single(await Rows()).PeriodXp);
        member.Remove(now.AddHours(1));
        await db.SaveChangesAsync();
        Assert.Empty(await Rows());
        member.Reactivate("Member", "user@example.org", TeamRoles.Member, now.AddDays(1));
        await db.SaveChangesAsync();
        Assert.Equal(10, Assert.Single(await Rows()).PeriodXp);
        pref.Update(false, "Member", now.AddDays(1));
        await db.SaveChangesAsync();
        Assert.Empty(await Rows());
    }
}
