using FluentResults;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetWorthTracker.Api.Models;
using NetWorthTracker.Application.FinancialDefinitions.Models;
using NetWorthTracker.Application.FinancialDefinitions.UseCases;
using NetWorthTracker.Application.User.UseCases.GetUserIdByLogin;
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
        var userId = await GetOwnerIdAsync(cancellationToken);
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
    [HttpGet("{id:guid}")]
    [ProducesResponseType<FinancialDefinitionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FinancialDefinitionResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var userId = await GetOwnerIdAsync(cancellationToken);
        if (userId is null)
        {
            return Unauthorized();
        }

        var definition = await mediator.Send(new GetFinancialDefinitionQuery(userId.Value, id), cancellationToken);
        return definition is null ? NotFound() : Ok(definition);
    }

    /// <summary>Adds a definition to the caller's asset or liability list.</summary>
    [HttpPost]
    [ProducesResponseType<FinancialDefinitionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialDefinitionResponse>> Create(
        CreateFinancialDefinitionRequest request, CancellationToken cancellationToken)
    {
        var userId = await GetOwnerIdAsync(cancellationToken);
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
    [HttpPut("{id:guid}")]
    [ProducesResponseType<FinancialDefinitionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialDefinitionResponse>> Update(
        Guid id, UpdateFinancialDefinitionRequest request, CancellationToken cancellationToken)
    {
        var userId = await GetOwnerIdAsync(cancellationToken);
        if (userId is null)
        {
            return Unauthorized();
        }

        var details = new FinancialDefinitionDetails(request.Name, request.Notes);
        var result = await mediator.Send(new UpdateFinancialDefinitionCommand(userId.Value, id, details), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : WriteError(result);
    }

    /// <summary>Deletes a definition owned by the caller.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var userId = await GetOwnerIdAsync(cancellationToken);
        if (userId is null)
        {
            return Unauthorized();
        }

        var deleted = await mediator.Send(new DeleteFinancialDefinitionCommand(userId.Value, id), cancellationToken);
        return deleted ? NoContent() : NotFound();
    }

    private async ValueTask<Guid?> GetOwnerIdAsync(CancellationToken cancellationToken)
    {
        var login = User.Identity?.Name;
        return string.IsNullOrEmpty(login) ? null : await mediator.Send(new GetUserIdByLoginQuery(login), cancellationToken);
    }

    private ActionResult InvalidFields(IDictionary<string, string[]> fields) =>
        ValidationProblem(new ValidationProblemDetails(fields) { Status = StatusCodes.Status400BadRequest });

    private ActionResult WriteError(Result<FinancialDefinitionResponse> result) =>
        result.Errors.Single() switch
        {
            FinancialDefinitionError.InvalidDetails invalid => InvalidFields(invalid.Fields),
            FinancialDefinitionError.DuplicateName duplicate =>
                Problem(statusCode: StatusCodes.Status409Conflict, title: "Duplicate definition name", detail: duplicate.Message),
            FinancialDefinitionError.NotFound => NotFound(),
            _ => throw new InvalidOperationException("Unexpected financial definition write result.")
        };
}
