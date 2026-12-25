using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Mistakes;
using LangLab.Content.Domain.Entities;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class SmartMistakesTests
{
    [Fact]
    public void UserMistake_MastersAfterTwoConsecutiveCorrectReviews_AndReopensOnNewMistake()
    {
        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var mistake = UserMistake.Create(
            Guid.NewGuid(),
            LanguageCode.FromTrusted("es"),
            MistakeSourceType.PracticeExercise,
            Guid.NewGuid(),
            "Translate: Where is the station?",
            "¿Dónde está la estación?",
            "¿Dónde es la estación?",
            now);

        Assert.True(mistake.IsActive);
        Assert.Equal(1, mistake.WrongCount);
        Assert.Equal(0, mistake.ConsecutiveCorrectCount);

        // 1st correct review -> still active (1/2)
        var mastered1 = mistake.RecordCorrectReview(now.AddHours(1));
        Assert.False(mastered1);
        Assert.True(mistake.IsActive);
        Assert.Equal(1, mistake.ConsecutiveCorrectCount);

        // 2nd consecutive correct review -> mastered!
        var mastered2 = mistake.RecordCorrectReview(now.AddHours(2));
        Assert.True(mastered2);
        Assert.False(mistake.IsActive);
        Assert.NotNull(mistake.MasteredAtUtc);

        // Another mistake later re-opens it and resets consecutive streak
        mistake.RecordMistake(null, null, "¿Dónde son?", now.AddDays(1));
        Assert.True(mistake.IsActive);
        Assert.Null(mistake.MasteredAtUtc);
        Assert.Equal(2, mistake.WrongCount);
        Assert.Equal(0, mistake.ConsecutiveCorrectCount);
    }

    [Fact]
    public void UserMistake_WrongAnswerResetsConsecutiveCorrectStreak()
    {
        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var mistake = UserMistake.Create(
            Guid.NewGuid(),
            LanguageCode.FromTrusted("es"),
            MistakeSourceType.SrsCard,
            Guid.NewGuid(),
            "el verano",
            "літо",
            null,
            now);

        Assert.False(mistake.RecordCorrectReview(now.AddMinutes(5)));
        Assert.Equal(1, mistake.ConsecutiveCorrectCount);

        mistake.RecordMistake(null, null, null, now.AddMinutes(10));
        Assert.Equal(0, mistake.ConsecutiveCorrectCount);
        Assert.Equal(2, mistake.WrongCount);
        Assert.True(mistake.IsActive);
    }
}
