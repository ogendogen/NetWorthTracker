using FluentResults;
using Mediator;
using NetWorthTracker.Application.FinancialDefinitions.Models;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed record CreateFinancialDefinitionCommand(
    Guid UserId, FinancialDefinitionKind Kind, FinancialDefinitionDetails Details)
    : ICommand<Result<FinancialDefinitionResponse>>;
