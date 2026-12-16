using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Abstractions;

public interface IExecutionJournal
{
    Task AddExecutionLogAsync(AiExecutionLog log, CancellationToken cancellationToken = default);
}
