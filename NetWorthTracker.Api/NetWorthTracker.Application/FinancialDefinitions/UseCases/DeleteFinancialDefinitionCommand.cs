using Mediator;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed record DeleteFinancialDefinitionCommand(Guid UserId, long Id) : ICommand<bool>;
