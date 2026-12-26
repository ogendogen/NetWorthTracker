using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using NetWorthTracker.Application.Entries;
using NetWorthTracker.Domain.Entries;

namespace NetWorthTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("net-worth-entries")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
public sealed class NetWorthEntriesController(IMediator mediator) : ControllerBase
{
    /// <summary>Lists 25 dates per page, newest first. The optional definition adds its amount to every row.</summary>
    [HttpGet]
    [ProducesResponseType<EntryPageResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EntryPageResponse>> List(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] long? definitionId,
        CancellationToken cancellationToken, [FromQuery, Range(1, int.MaxValue / EntryHistoryQuery.PageSize)] int page = 1)
    {
        if (User.GetOwnerId() is not Guid owner)
        {
            return Unauthorized();
        }

        if (from > to)
        {
            ModelState.AddModelError("from", "Choose a start date no later than the end date.");
            return ValidationProblem(ModelState);
        }

        var history = await mediator.Send(new EntryHistoryQuery(owner, from, to, definitionId, page), cancellationToken);
        if (history is null)
        {
            ModelState.AddModelError("definitionId", "The definition was not found.");
            return ValidationProblem(ModelState);
        }

        return Ok(history);
    }

    /// <summary>Gets the original balances of one entry, including archived items.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType<EntryResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EntryResponse>> GetById(long id, CancellationToken cancellationToken)
    {
        if (User.GetOwnerId() is not Guid owner)
        {
            return Unauthorized();
        }

        var entry = await mediator.Send(new GetEntryQuery(owner, id), cancellationToken);
        return entry is null ? InvalidEntry(EntryFailure.EntryNotFound) : Ok(entry);
    }

    /// <summary>Gets the closest non-empty entry strictly before the selected date.</summary>
    [HttpGet("previous")]
    [ProducesResponseType<EntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult<EntryResponse>> Previous(
        [FromQuery, BindRequired] DateOnly date, CancellationToken cancellationToken)
    {
        if (User.GetOwnerId() is not Guid owner)
        {
            return Unauthorized();
        }

        var entry = await mediator.Send(new PreviousEntryQuery(owner, date), cancellationToken);
        return entry is null ? NoContent() : Ok(entry);
    }

    /// <summary>Creates a dated entry for all active definitions.</summary>
    [HttpPost]
    [ProducesResponseType<EntryResponse>(StatusCodes.Status201Created)]
    public Task<ActionResult<EntryResponse>> Create(EntryRequest request, CancellationToken cancellationToken) =>
        Save(null, request, cancellationToken);

    /// <summary>Replaces balances at the supplied version, or refills an empty date.</summary>
    [HttpPut("{id}")]
    [ProducesResponseType<EntryResponse>(StatusCodes.Status200OK)]
    public Task<ActionResult<EntryResponse>> Update(long id, EntryRequest request, CancellationToken cancellationToken) =>
        Save(id, request, cancellationToken);

    /// <summary>Removes the selected version of an entry and its balances, not its definitions.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(long id, [FromQuery, BindRequired] Guid version, CancellationToken cancellationToken)
    {
        if (User.GetOwnerId() is not Guid owner)
        {
            return Unauthorized();
        }

        var failure = await mediator.Send(new DeleteEntryCommand(owner, id, version), cancellationToken);
        return failure is null ? NoContent() : InvalidEntry(failure.Value);
    }

    private async Task<ActionResult<EntryResponse>> Save(long? id, EntryRequest request, CancellationToken cancellationToken)
    {
        if (User.GetOwnerId() is not Guid owner)
        {
            return Unauthorized();
        }

        var result = await mediator.Send(new SaveEntryCommand(owner, id, request), cancellationToken);
        if (result.Failure is EntryFailure failure)
        {
            return InvalidEntry(failure, result.ExistingId);
        }

        var entry = result.Entry ?? throw new InvalidOperationException("Expected the saved entry.");
        return id is null ? CreatedAtAction(nameof(GetById), new { id = entry.Id }, entry) : Ok(entry);
    }

    private ActionResult InvalidEntry(EntryFailure failure, long? existingId = null)
    {
        var (field, message) = failure switch
        {
            EntryFailure.EntryNotFound => ("id", "The entry was not found."),
            EntryFailure.EntryModified => ("version", "Reload this entry before changing it."),
            EntryFailure.DuplicateEntryDate => ("entryDate", "An entry already exists for this date."),
            EntryFailure.FutureEntryDate => ("entryDate", "Choose today or an earlier date."),
            EntryFailure.InvalidAmount => ("values", "Use a non-negative PLN amount with at most two decimal places."),
            EntryFailure.MissingDefinitionValue => ("values", "At least one balance is required."),
            EntryFailure.DuplicateDefinitionValue => ("values", "Enter each balance once."),
            EntryFailure.DefinitionsChanged => ("values", "The balances do not match the current definition set."),
            _ => throw new InvalidOperationException("Unexpected entry error.")
        };
        var details = new ValidationProblemDetails(new Dictionary<string, string[]> { [field] = [message] })
        {
            Status = StatusCodes.Status400BadRequest
        };
        details.Extensions["code"] = JsonNamingPolicy.SnakeCaseLower.ConvertName(failure.ToString());
        if (existingId.HasValue)
        {
            details.Extensions["existingId"] = existingId;
        }

        return ValidationProblem(details);
    }
}
