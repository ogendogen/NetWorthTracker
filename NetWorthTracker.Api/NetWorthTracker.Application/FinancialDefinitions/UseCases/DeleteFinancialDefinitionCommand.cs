using Mediator;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed record DeleteFinancialDefinitionCommand(Guid UserId, Guid Id) : ICommand<bool>;
