using FluentResults;
using Mediator;
using NetWorthTracker.Application.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed record UpdateFinancialDefinitionCommand(Guid UserId, long Id, FinancialDefinitionDetails Details)
    : ICommand<Result<FinancialDefinitionResponse>>;
