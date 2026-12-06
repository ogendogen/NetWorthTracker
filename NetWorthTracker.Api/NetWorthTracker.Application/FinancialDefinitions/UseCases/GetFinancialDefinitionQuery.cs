using Mediator;
using NetWorthTracker.Application.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed record GetFinancialDefinitionQuery(Guid UserId, Guid Id) : IQuery<FinancialDefinitionResponse?>;
