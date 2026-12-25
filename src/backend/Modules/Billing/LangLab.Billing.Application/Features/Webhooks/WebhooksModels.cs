namespace LangLab.Billing.Application;

public sealed record WebhookHandleResultDto(string Status, string EventType, bool AlreadyProcessed);
