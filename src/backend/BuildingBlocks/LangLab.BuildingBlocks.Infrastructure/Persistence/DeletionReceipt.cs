namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

/// <summary>Committed with the module's changes so replay returns the original deletion counts.</summary>
public sealed record DeletionReceipt(Guid Id, int RecordsDeleted, int RecordsAnonymized);
