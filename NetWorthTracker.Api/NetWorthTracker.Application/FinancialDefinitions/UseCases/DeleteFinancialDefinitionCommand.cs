using Mediator;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed record DeleteFinancialDefinitionCommand(Guid UserId, long Id, string? Confirmation) : ICommand<DefinitionDeletionResult>;
