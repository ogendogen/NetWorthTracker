using FluentResults;
using FluentValidation;
using Mediator;
using NetWorthTracker.Application.FinancialDefinitions.Models;
using NetWorthTracker.Domain.FinancialDefinitions.Exceptions;
using NetWorthTracker.Domain.FinancialDefinitions.Interfaces;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.FinancialDefinitions.UseCases;

public sealed class FinancialDefinitionHandler(
    IFinancialDefinitionRepository repository,
    IValidator<FinancialDefinitionDetails> validator)
    : IQueryHandler<ListFinancialDefinitionsQuery, IReadOnlyList<FinancialDefinitionResponse>>,
        IQueryHandler<GetFinancialDefinitionQuery, FinancialDefinitionResponse?>,
        ICommandHandler<CreateFinancialDefinitionCommand, Result<FinancialDefinitionResponse>>,
        ICommandHandler<UpdateFinancialDefinitionCommand, Result<FinancialDefinitionResponse>>,
        ICommandHandler<SetDefinitionArchivedCommand, bool>,
        IQueryHandler<GetDeletionImpactQuery, DefinitionDeletionImpact?>,
        ICommandHandler<DeleteFinancialDefinitionCommand, DefinitionDeletionResult>
{
    public async ValueTask<IReadOnlyList<FinancialDefinitionResponse>> Handle(
        ListFinancialDefinitionsQuery query, CancellationToken cancellationToken)
    {
        var definitions = await repository.ListAsync(query.UserId, query.Kind, query.IncludeArchived, cancellationToken);
        return definitions.Select(ToResponse).ToArray();
    }

    public async ValueTask<FinancialDefinitionResponse?> Handle(
        GetFinancialDefinitionQuery query, CancellationToken cancellationToken)
    {
        var definition = await repository.GetAsync(query.UserId, query.Id, cancellationToken);
        return definition is null ? null : ToResponse(definition);
    }

    public async ValueTask<Result<FinancialDefinitionResponse>> Handle(
        CreateFinancialDefinitionCommand command, CancellationToken cancellationToken)
    {
        var invalidDetails = await ValidateDetailsAsync(command.Details, cancellationToken);
        if (invalidDetails is not null)
        {
            return Result.Fail<FinancialDefinitionResponse>(invalidDetails);
        }

        var definition = new FinancialDefinition(
            command.UserId, command.Kind, command.Details.Name, command.Details.Notes);

        if (await repository.NameExistsAsync(
                command.UserId, command.Kind, command.Details.Name, excludedId: null, cancellationToken))
        {
            return Result.Fail<FinancialDefinitionResponse>(new FinancialDefinitionError.DuplicateName());
        }

        try
        {
            await repository.AddAsync(definition, cancellationToken);
            return Result.Ok(ToResponse(definition));
        }
        catch (DuplicateFinancialDefinitionNameException)
        {
            // A concurrent request can still win the race after the check above.
            return Result.Fail<FinancialDefinitionResponse>(new FinancialDefinitionError.DuplicateName());
        }
    }

    public async ValueTask<Result<FinancialDefinitionResponse>> Handle(
        UpdateFinancialDefinitionCommand command, CancellationToken cancellationToken)
    {
        var invalidDetails = await ValidateDetailsAsync(command.Details, cancellationToken);
        if (invalidDetails is not null)
        {
            return Result.Fail<FinancialDefinitionResponse>(invalidDetails);
        }

        var existing = await repository.GetAsync(command.UserId, command.Id, cancellationToken);
        if (existing is null)
        {
            return Result.Fail<FinancialDefinitionResponse>(new FinancialDefinitionError.NotFound());
        }

        if (await repository.NameExistsAsync(
                command.UserId, existing.Kind, command.Details.Name, command.Id, cancellationToken))
        {
            return Result.Fail<FinancialDefinitionResponse>(new FinancialDefinitionError.DuplicateName());
        }

        try
        {
            var definition = await repository.UpdateAsync(
                command.UserId, command.Id, command.Details.Name, command.Details.Notes, cancellationToken);

            return definition is null
                ? Result.Fail<FinancialDefinitionResponse>(new FinancialDefinitionError.NotFound())
                : Result.Ok(ToResponse(definition));
        }
        catch (DuplicateFinancialDefinitionNameException)
        {
            return Result.Fail<FinancialDefinitionResponse>(new FinancialDefinitionError.DuplicateName());
        }
    }

    public async ValueTask<bool> Handle(SetDefinitionArchivedCommand command, CancellationToken cancellationToken) =>
        await repository.SetArchivedAsync(command.UserId, command.Id, command.Archived, cancellationToken);

    public async ValueTask<DefinitionDeletionImpact?> Handle(GetDeletionImpactQuery query, CancellationToken cancellationToken) =>
        await repository.GetDeletionImpactAsync(query.UserId, query.Id, cancellationToken);

    public async ValueTask<DefinitionDeletionResult> Handle(DeleteFinancialDefinitionCommand command, CancellationToken cancellationToken) =>
        await repository.DeleteAsync(command.UserId, command.Id, command.Confirmation, cancellationToken);

    private static FinancialDefinitionResponse ToResponse(FinancialDefinition definition) =>
        new(definition.Id, definition.Kind, definition.Name, definition.Notes, definition.IsArchived);

    private async Task<FinancialDefinitionError.InvalidDetails?> ValidateDetailsAsync(
        FinancialDefinitionDetails details, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(details, cancellationToken);
        return validation.IsValid ? null : new FinancialDefinitionError.InvalidDetails(validation.ToDictionary());
    }
}
