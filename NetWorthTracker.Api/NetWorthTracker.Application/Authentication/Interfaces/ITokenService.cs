using FluentResults;
using NetWorthTracker.Application.User.Models.Login;

namespace NetWorthTracker.Application.Authentication.Interfaces;

public interface ITokenService
{
    LoginResponse CreateLoginResponse(Guid userId, string userName);

    string GenerateEmailToken(string userEmail);

    Result<string?> ValidateEmailToken(string token, out string? email);

    string GeneratePasswordResetToken(string userEmail);

    Result<string?> ValidatePasswordResetToken(string token, out string? email);
}