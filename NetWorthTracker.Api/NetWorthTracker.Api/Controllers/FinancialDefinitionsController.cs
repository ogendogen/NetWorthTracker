using FluentResults;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetWorthTracker.Api.Models;
using NetWorthTracker.Application.FinancialDefinitions.Models;
using NetWorthTracker.Application.FinancialDefinitions.UseCases;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("financial-definitions")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class FinancialDefinitionsController(IMediator mediator) : ControllerBase
{
    /// <summary>Lists the caller's definitions of the specified kind in name order.</summary>
    /// <param name="kind">The definition kind: asset or liability.</param>
    /// <param name="includeArchived">Include archived definitions for management and history.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<FinancialDefinitionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<FinancialDefinitionResponse>>> List(
        [FromQuery] string kind, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        var userId = User.GetOwnerId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var definitionKind = kind switch
        {
            "asset" => FinancialDefinitionKind.Asset,
            "liability" => FinancialDefinitionKind.Liability,
            _ => (FinancialDefinitionKind?)null
        };

        if (definitionKind is null)
        {
            return InvalidFields(new Dictionary<string, string[]> { ["kind"] = ["Choose asset or liability."] });
        }

        return Ok(await mediator.Send(new ListFinancialDefinitionsQuery(userId.Value, definitionKind.Value, includeArchived), cancellationToken));
    }

    /// <summary>Gets an asset or liability definition owned by the caller.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType<FinancialDefinitionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialDefinitionResponse>> GetById(long id, CancellationToken cancellationToken)
    {
        var userId = User.GetOwnerId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var definition = await mediator.Send(new GetFinancialDefinitionQuery(userId.Value, id), cancellationToken);
        return definition is null ? DefinitionNotFound() : Ok(definition);
    }

    /// <summary>Adds a definition to the caller's asset or liability list.</summary>
    [HttpPost]
    [ProducesResponseType<FinancialDefinitionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialDefinitionResponse>> Create(
        CreateFinancialDefinitionRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetOwnerId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var details = new FinancialDefinitionDetails(request.Name, request.Notes);
        var result = await mediator.Send(
            new CreateFinancialDefinitionCommand(userId.Value, request.Kind, details), cancellationToken);

        return result.IsSuccess ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value) : WriteError(result);
    }

    /// <summary>Replaces the caller's definition name and optional notes.</summary>
    [HttpPut("{id}")]
    [ProducesResponseType<FinancialDefinitionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialDefinitionResponse>> Update(
        long id, UpdateFinancialDefinitionRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetOwnerId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var details = new FinancialDefinitionDetails(request.Name, request.Notes);
        var result = await mediator.Send(new UpdateFinancialDefinitionCommand(userId.Value, id, details), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : WriteError(result);
    }

    /// <summary>Hides this definition from new entries without changing history.</summary>
    [HttpPost("{id}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Archive(long id, CancellationToken cancellationToken) =>
        SetArchived(id, true, cancellationToken);

    /// <summary>Makes an archived definition available for new entries.</summary>
    [HttpPost("{id}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Restore(long id, CancellationToken cancellationToken) =>
        SetArchived(id, false, cancellationToken);

    /// <summary>Previews the affected dates and returns the confirmation required to erase balances.</summary>
    [HttpGet("{id}/deletion-impact")]
    [ProducesResponseType<DefinitionDeletionImpact>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DefinitionDeletionImpact>> Impact(long id, CancellationToken cancellationToken)
    {
        if (User.GetOwnerId() is not Guid userId)
        {
            return Unauthorized();
        }

        var impact = await mediator.Send(new GetDeletionImpactQuery(userId, id), cancellationToken);
        return impact is null ? DefinitionNotFound() : Ok(impact);
    }

    /// <summary>Permanently deletes a definition and its balances after verifying the preview.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(long id, [FromQuery] string? confirmation, CancellationToken cancellationToken)
    {
        var userId = User.GetOwnerId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await mediator.Send(new DeleteFinancialDefinitionCommand(userId.Value, id, confirmation), cancellationToken);
        return result switch
        {
            DefinitionDeletionResult.Deleted => NoContent(),
            DefinitionDeletionResult.NotFound => DefinitionNotFound(),
            DefinitionDeletionResult.ImpactChanged => InvalidFields(
                new Dictionary<string, string[]> { ["confirmation"] = ["Review the current deletion impact."] }, "deletion_impact_changed"),
            _ => throw new InvalidOperationException("Unexpected deletion result.")
        };
    }

    private async Task<IActionResult> SetArchived(long id, bool archived, CancellationToken cancellationToken)
    {
        if (User.GetOwnerId() is not Guid userId)
        {
            return Unauthorized();
        }

        return await mediator.Send(new SetDefinitionArchivedCommand(userId, id, archived), cancellationToken)
            ? NoContent() : DefinitionNotFound();
    }

    private ActionResult InvalidFields(IDictionary<string, string[]> fields, string? code = null)
    {
        var details = new ValidationProblemDetails(fields) { Status = StatusCodes.Status400BadRequest };
        if (code is not null)
        {
            details.Extensions["code"] = code;
        }

        return ValidationProblem(details);
    }

    // Missing and foreign IDs share this response so callers cannot probe other users' definitions.
    private ActionResult DefinitionNotFound() =>
        InvalidFields(
            new Dictionary<string, string[]> { ["id"] = [new FinancialDefinitionError.NotFound().Message] },
            FinancialDefinitionError.NotFound.Code);

    private ActionResult WriteError(Result<FinancialDefinitionResponse> result) =>
        result.Errors.Single() switch
        {
            FinancialDefinitionError.InvalidDetails invalid => InvalidFields(invalid.Fields),
            FinancialDefinitionError.DuplicateName duplicate => InvalidFields(
                new Dictionary<string, string[]> { ["name"] = [duplicate.Message] },
                FinancialDefinitionError.DuplicateName.Code),
            FinancialDefinitionError.NotFound => DefinitionNotFound(),
            _ => throw new InvalidOperationException("Unexpected financial definition write result.")
        };
}
