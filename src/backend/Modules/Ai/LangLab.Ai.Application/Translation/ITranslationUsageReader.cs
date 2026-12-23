namespace LangLab.Ai.Application.Translation;

public interface ITranslationUsageReader
{
    Task<long> GetUserMonthlyCharactersAsync(Guid userId, DateTimeOffset monthStartUtc, CancellationToken ct);
    Task<bool> IsCircuitOpenAsync(string provider, DateTimeOffset nowUtc, int circuitFailures, int circuitSeconds, CancellationToken ct);
}
