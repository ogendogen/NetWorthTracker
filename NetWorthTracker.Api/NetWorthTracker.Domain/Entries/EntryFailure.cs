namespace NetWorthTracker.Domain.Entries;

public enum EntryFailure
{
    EntryNotFound,
    EntryModified,
    DuplicateEntryDate,
    FutureEntryDate,
    InvalidAmount,
    MissingDefinitionValue,
    DuplicateDefinitionValue,
    DefinitionsChanged
}
