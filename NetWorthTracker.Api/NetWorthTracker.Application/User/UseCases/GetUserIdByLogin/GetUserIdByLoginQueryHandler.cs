using Mediator;
using NetWorthTracker.Domain.User.Interfaces;

namespace NetWorthTracker.Application.User.UseCases.GetUserIdByLogin;

public sealed class GetUserIdByLoginQueryHandler(IUserRepository repository) : IQueryHandler<GetUserIdByLoginQuery, Guid?>
{
    public async ValueTask<Guid?> Handle(GetUserIdByLoginQuery query, CancellationToken cancellationToken) =>
        await repository.GetUserIdByLoginAsync(query.Login, cancellationToken);
}
