using LangLab.BuildingBlocks.Domain.Learning;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class LearningGoalCatalogTests
{
    [Fact]
    public void Catalog_CoversEveryLearningGoalEnumValueWithLocalizedLabelsTopicsAndKeywords()
    {
        foreach (var goal in Enum.GetValues<LearningGoal>())
        {
            var descriptor = LearningGoalCatalog.Get(goal);
            Assert.Equal(goal, descriptor.Goal);
            Assert.False(string.IsNullOrWhiteSpace(descriptor.Code));
            Assert.False(string.IsNullOrWhiteSpace(descriptor.GetLabel("uk")));
            Assert.False(string.IsNullOrWhiteSpace(descriptor.GetLabel("en")));
            Assert.NotEmpty(descriptor.GetTopics("uk"));
            Assert.NotEmpty(descriptor.GetTopics("en"));
            Assert.NotEmpty(descriptor.GetKeywords("uk"));
            Assert.NotEmpty(descriptor.GetKeywords("en"));
            Assert.False(string.IsNullOrWhiteSpace(descriptor.RecommendedRoleplayScenarioId));
        }
    }

    [Fact]
    public void ResolveEffectiveGoals_ParsesExplicitGoalsAndInfersRelatedGoalsFromInterests()
    {
        var goals = LearningGoalCatalog.ResolveEffectiveGoals(
            goalCodes: ["travel", "WORK", "unknown-value"],
            interestCodes: ["daily-life", "cinema"]);

        Assert.Contains(LearningGoal.Travel, goals);
        Assert.Contains(LearningGoal.Work, goals);
        Assert.Contains(LearningGoal.Relocation, goals); // inferred from daily-life
        Assert.Contains(LearningGoal.Culture, goals);    // inferred from cinema
    }

    [Fact]
    public void ScoreRelevance_RanksGoalMatchingLessonTitlesHigherAcrossLocales()
    {
        var workGoals = new[] { LearningGoal.Work };
        var workScoreUk = LearningGoalCatalog.ScoreRelevance("Професії, робота та ділове листування", workGoals);
        var unrelatedScoreUk = LearningGoalCatalog.ScoreRelevance("Алфавіт і голосні", workGoals);
        Assert.True(workScoreUk > unrelatedScoreUk);

        var travelGoals = new[] { LearningGoal.Travel };
        var travelScoreEn = LearningGoalCatalog.ScoreRelevance("Hotel booking and airport transport", travelGoals, "en");
        Assert.True(travelScoreEn >= 3);

        Assert.Contains("Робота", LearningGoalCatalog.FormatGoalsSummary(workGoals, "uk"));
        Assert.Contains("Work", LearningGoalCatalog.FormatGoalsSummary(workGoals, "en"));
    }
}
