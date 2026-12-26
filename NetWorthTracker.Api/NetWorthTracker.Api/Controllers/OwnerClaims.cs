using System.Security.Claims;
using NetWorthTracker.Application.Authentication.Services;

namespace NetWorthTracker.Api.Controllers;

internal static class OwnerClaims
{
    public static Guid? GetOwnerId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(TokenService.UserIdClaimType), out var id) ? id : null;
}
