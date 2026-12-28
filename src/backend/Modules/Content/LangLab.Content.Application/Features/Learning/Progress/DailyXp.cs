namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed record DailyXp(int Earned, int GoalBonus)
{
    public int Total => Earned + GoalBonus;
    public bool GoalMet(int goalPoints) => GoalBonus > 0 || Earned >= goalPoints;
}
