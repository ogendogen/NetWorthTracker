using Mediator;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed record GetDeletionImpactQuery(Guid UserId, long Id) : IQuery<DefinitionDeletionImpact?>;
