using Mediator;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed record SetDefinitionArchivedCommand(Guid UserId, long Id, bool Archived) : ICommand<bool>;
