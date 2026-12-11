using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NetWorthTracker.Application.Authentication.Interfaces;
using NetWorthTracker.Application.User.Models.Login;
using NetWorthTracker.Application.User.UseCases.Login;
using NetWorthTracker.Domain.User.Interfaces;

namespace NetWorthTracker.UnitTests.User.UseCases.Login;

public class LoginCommandHandlerTests
{
    [Test]
    public async Task GivenInvalidCredentials_WhenHandlingLogin_ThenReturnsErrorResult()
    {
        // Arrange
        const string username = "test-user";
        const string password = "invalid-password";
        const string expectedErrorMessage = "User with provided credentials does not exist.";
        var cancellationToken = new CancellationTokenSource().Token;
        var userRepository = IUserRepository.Mock();
        var tokenService = ITokenService.Mock();
        var logger = ILogger<LoginCommandHandler>.Mock();
        using var services = new ServiceCollection()
            .AddSingleton<IValidator<LoginCommand>, LoginCommandValidator>()
            .BuildServiceProvider();
        userRepository.LoginAsync(username, password, cancellationToken).Returns(false);
        var handler = new LoginCommandHandler(
            userRepository.Object,
            tokenService.Object,
            services,
            logger: logger.Object);
        var command = new LoginCommand(username, password);

        // Act
        var result = await handler.Handle(command, cancellationToken);

        // Assert
        await Assert.That(result.IsFailed).IsTrue();

        var error = result.Errors.Single();
        await Assert.That(error).IsNotNull();
        await Assert.That(error.Message).IsEqualTo(expectedErrorMessage);
        userRepository.LoginAsync(username, password, cancellationToken).WasCalled(Times.Once);
        tokenService.CreateLoginResponse(Any<Guid>(), Any<string>()).WasNeverCalled();
    }

    [Test]
    public async Task GivenValidCredentials_WhenHandlingLogin_ThenIssuesTokenForThePersistedUserId()
    {
        // Arrange
        const string username = "test-user";
        const string password = "valid-password";
        var userId = Guid.NewGuid();
        var cancellationToken = new CancellationTokenSource().Token;
        var expected = new LoginResponse("access-token", DateTimeOffset.UtcNow.AddHours(1), username);
        var userRepository = IUserRepository.Mock();
        var tokenService = ITokenService.Mock();
        var logger = ILogger<LoginCommandHandler>.Mock();
        using var services = new ServiceCollection()
            .AddSingleton<IValidator<LoginCommand>, LoginCommandValidator>()
            .BuildServiceProvider();
        userRepository.LoginAsync(username, password, cancellationToken).Returns(true);
        userRepository.GetUserIdByLoginAsync(username, cancellationToken).Returns(userId);
        tokenService.CreateLoginResponse(userId, username).Returns(expected);
        var handler = new LoginCommandHandler(
            userRepository.Object,
            tokenService.Object,
            services,
            logger: logger.Object);

        // Act
        var result = await handler.Handle(new LoginCommand(username, password), cancellationToken);

        // Assert
        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value).IsEqualTo(expected);
        tokenService.CreateLoginResponse(userId, username).WasCalled(Times.Once);
    }
}
