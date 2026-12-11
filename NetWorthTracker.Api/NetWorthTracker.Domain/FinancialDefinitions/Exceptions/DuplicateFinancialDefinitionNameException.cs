namespace NetWorthTracker.Domain.FinancialDefinitions.Exceptions;

public sealed class DuplicateFinancialDefinitionNameException(Exception innerException)
    : Exception("A definition with that name already exists in this list.", innerException);
