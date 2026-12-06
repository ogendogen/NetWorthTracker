using Mediator;

namespace NetWorthTracker.Application.User.UseCases.GetUserIdByLogin;

public sealed record GetUserIdByLoginQuery(string Login) : IQuery<Guid?>;
