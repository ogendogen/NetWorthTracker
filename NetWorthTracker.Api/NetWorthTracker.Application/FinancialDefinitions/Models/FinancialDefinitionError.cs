using FluentResults;

namespace NetWorthTracker.Application.FinancialDefinitions.Models;

public abstract class FinancialDefinitionError(string message) : Error(message)
{
    public sealed class InvalidDetails(IDictionary<string, string[]> fields)
        : FinancialDefinitionError("The definition details are invalid.")
    {
        public IDictionary<string, string[]> Fields { get; } = fields;
    }

    public sealed class DuplicateName() : FinancialDefinitionError("A definition with that name already exists in this list.")
    {
        public const string Code = "duplicate_name";
    }

    public sealed class NotFound() : FinancialDefinitionError("The definition was not found.")
    {
        public const string Code = "definition_not_found";
    }
}
