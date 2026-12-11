using System.Security.Claims;
using FluentResults;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetWorthTracker.Api.Models;
using NetWorthTracker.Application.Authentication.Services;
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
    /// <param name="cancellationToken">The request cancellation token.</param>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<FinancialDefinitionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<FinancialDefinitionResponse>>> List(
        [FromQuery] string kind, CancellationToken cancellationToken)
    {
        var userId = GetOwnerId();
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

        return Ok(await mediator.Send(new ListFinancialDefinitionsQuery(userId.Value, definitionKind.Value), cancellationToken));
    }

    /// <summary>Gets an asset or liability definition owned by the caller.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType<FinancialDefinitionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialDefinitionResponse>> GetById(long id, CancellationToken cancellationToken)
    {
        var userId = GetOwnerId();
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
        var userId = GetOwnerId();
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
        var userId = GetOwnerId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var details = new FinancialDefinitionDetails(request.Name, request.Notes);
        var result = await mediator.Send(new UpdateFinancialDefinitionCommand(userId.Value, id, details), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : WriteError(result);
    }

    /// <summary>Deletes a definition owned by the caller.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        var userId = GetOwnerId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var deleted = await mediator.Send(new DeleteFinancialDefinitionCommand(userId.Value, id), cancellationToken);
        return deleted ? NoContent() : DefinitionNotFound();
    }

    private Guid? GetOwnerId() =>
        Guid.TryParse(User.FindFirstValue(TokenService.UserIdClaimType), out var userId) ? userId : null;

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
