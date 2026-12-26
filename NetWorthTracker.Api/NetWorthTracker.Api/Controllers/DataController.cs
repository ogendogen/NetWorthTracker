using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetWorthTracker.Application.Entries;

namespace NetWorthTracker.Api.Controllers;

[ApiController]
[Authorize]
public sealed class DataController(IMediator mediator) : ControllerBase
{
    /// <summary>Returns the caller's latest non-empty snapshot, or no content before the first balance.</summary>
    [HttpGet("/data")]
    [ProducesResponseType<EntrySummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<EntrySummaryResponse>> Get(CancellationToken cancellationToken)
    {
        if (User.GetOwnerId() is not Guid owner)
        {
            return Unauthorized();
        }

        var summary = await mediator.Send(new LatestSummaryQuery(owner), cancellationToken);
        return summary is null ? NoContent() : Ok(summary);
    }
}