namespace LangLab.BuildingBlocks.Application.Abstractions;

public interface IPlanTokenLimits
{
    int MonthlyTokensPerAgent(string planCode);
}
