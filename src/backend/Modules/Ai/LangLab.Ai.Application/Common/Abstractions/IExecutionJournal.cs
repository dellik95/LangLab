using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Common.Abstractions;

public interface IExecutionJournal
{
    Task AddExecutionLogAsync(AiExecutionLog log, CancellationToken cancellationToken = default);
}
