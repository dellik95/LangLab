using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Contracts;

namespace LangLab.Content.Infrastructure.Exercises;

public sealed class PrivatePracticeSessionLauncher(CreatePrivateSessionFromSpecsCommandHandler practiceSessionHandler)
    : IPrivatePracticeSessionLauncher
{
    public Task<Guid> StartPrivateSessionAsync(
        StartPrivatePracticeSessionCommand command,
        CancellationToken cancellationToken = default) =>
        practiceSessionHandler.HandleAsync(
            command.UserId,
            command.TargetLanguage,
            command.Mode,
            command.Items,
            command.SessionId,
            cancellationToken);
}
