namespace LangLab.Identity.Application.Abstractions;

public interface IEmailSender
{
    Task SendAsync(TransactionalEmailMessage message, CancellationToken cancellationToken = default);
}
