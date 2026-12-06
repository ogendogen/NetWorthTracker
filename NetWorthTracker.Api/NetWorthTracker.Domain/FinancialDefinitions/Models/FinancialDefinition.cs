namespace NetWorthTracker.Domain.FinancialDefinitions.Models;

public sealed class FinancialDefinition
{
    public const int NameMaxLength = 100;
    public const int NotesMaxLength = 500;

    public FinancialDefinition(Guid userId, FinancialDefinitionKind kind, string name, string? notes)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Kind = kind;
        UpdateDetails(name, notes);
    }

    private FinancialDefinition()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public FinancialDefinitionKind Kind { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NameKey { get; private set; } = string.Empty;

    public string? Notes { get; private set; }

    public void UpdateDetails(string name, string? notes)
    {
        Name = name.Trim();
        NameKey = Name.ToUpperInvariant();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes;
    }
}
