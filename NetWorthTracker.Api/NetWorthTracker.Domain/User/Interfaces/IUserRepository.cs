namespace NetWorthTracker.Domain.User.Interfaces;

public interface IUserRepository
{
    Task<bool> LoginAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default);

    Task<bool> RegisterAsync(
        string username,
        string password,
        string email,
        CancellationToken cancellationToken = default);

    Task<Models.User?> GetByUsernameOrEmailAsync(
        string username,
        string email,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetUserIdByLoginAsync(string login, CancellationToken cancellationToken);

    Task<bool> ConfirmEmailByEmail(
        string email,
        CancellationToken cancellationToken = default);

    Task<Models.User?> GetByEmailAsync(
        string email,
        CancellationToken cancellationToken = default);

    Task<bool> UpdatePasswordByEmailAsync(
        string email,
        string newPassword,
        CancellationToken cancellationToken = default);
}