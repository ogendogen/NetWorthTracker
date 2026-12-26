using Mediator;
using NetWorthTracker.Application.FinancialDefinitions.Models;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed record ListFinancialDefinitionsQuery(Guid UserId, FinancialDefinitionKind Kind, bool IncludeArchived)
    : IQuery<IReadOnlyList<FinancialDefinitionResponse>>;
