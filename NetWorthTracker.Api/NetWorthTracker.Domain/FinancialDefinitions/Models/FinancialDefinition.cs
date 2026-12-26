namespace NetWorthTracker.Domain.FinancialDefinitions.Models;

public sealed class FinancialDefinition
{
    public const int NameMaxLength = 100;
    public const int NotesMaxLength = 500;

    public FinancialDefinition(Guid userId, FinancialDefinitionKind kind, string name, string? notes)
    {
        UserId = userId;
        Kind = kind;
        UpdateDetails(name, notes);
    }

    private FinancialDefinition()
    {
    }

    public long Id { get; private set; }

    public Guid UserId { get; private set; }

    public FinancialDefinitionKind Kind { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NameKey { get; private set; } = string.Empty;

    public string? Notes { get; private set; }

    public bool IsArchived { get; private set; }

    public static string NormalizeName(string name) => name.Trim();

    public static string CreateNameKey(string name) => NormalizeName(name).ToUpperInvariant();

    public static string? NormalizeNotes(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes;

    public void UpdateDetails(string name, string? notes)
    {
        Name = NormalizeName(name);
        NameKey = CreateNameKey(name);
        Notes = NormalizeNotes(notes);
    }
}
