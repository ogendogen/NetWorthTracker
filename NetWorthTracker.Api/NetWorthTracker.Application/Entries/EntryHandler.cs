using Mediator;
using NetWorthTracker.Domain.Entries;
using NetWorthTracker.Domain.FinancialDefinitions.Interfaces;

namespace NetWorthTracker.Application.Entries;

public sealed class EntryHandler(IEntryRepository entries, IFinancialDefinitionRepository definitions, TimeProvider clock) :
    ICommandHandler<SaveEntryCommand, SaveEntryCommand.Outcome>,
    ICommandHandler<DeleteEntryCommand, EntryFailure?>,
    IQueryHandler<GetEntryQuery, EntryResponse?>,
    IQueryHandler<PreviousEntryQuery, EntryResponse?>,
    IQueryHandler<LatestSummaryQuery, EntrySummaryResponse?>,
    IQueryHandler<EntryHistoryQuery, EntryPageResponse?>
{
    private static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public async ValueTask<SaveEntryCommand.Outcome> Handle(SaveEntryCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Warsaw).DateTime);
        if (request.EntryDate > today)
        {
            return new(null, EntryFailure.FutureEntryDate);
        }

        if (request.Values.Count == 0)
        {
            return new(null, EntryFailure.MissingDefinitionValue);
        }

        var amounts = new Dictionary<long, decimal>();
        foreach (var value in request.Values)
        {
            if (value is null || !EntryValue.IsValid(value.Amount))
            {
                return new(null, EntryFailure.InvalidAmount);
            }

            if (!amounts.TryAdd(value.DefinitionId, value.Amount))
            {
                return new(null, EntryFailure.DuplicateDefinitionValue);
            }
        }

        var (entry, failure) = await entries.SaveAsync(
            command.Owner, command.Id, request.Version, request.EntryDate, amounts, cancellationToken);
        return failure is not null
            ? new(null, failure, entry?.Id)
            : new(EntryResponse.From(entry ?? throw new InvalidOperationException("The saved entry is missing.")));
    }

    public async ValueTask<EntryFailure?> Handle(DeleteEntryCommand command, CancellationToken cancellationToken) =>
        await entries.DeleteAsync(command.Owner, command.Id, command.Version, cancellationToken);

    public async ValueTask<EntryResponse?> Handle(GetEntryQuery query, CancellationToken cancellationToken)
    {
        var entry = await entries.GetAsync(query.Owner, query.Id, cancellationToken);
        return entry is null ? null : EntryResponse.From(entry);
    }

    public async ValueTask<EntryResponse?> Handle(PreviousEntryQuery query, CancellationToken cancellationToken)
    {
        var entry = await entries.LatestAsync(query.Owner, query.Date, cancellationToken);
        return entry is null ? null : EntryResponse.From(entry);
    }

    public async ValueTask<EntrySummaryResponse?> Handle(LatestSummaryQuery query, CancellationToken cancellationToken)
    {
        var entry = await entries.LatestAsync(query.Owner, null, cancellationToken);
        return entry is null ? null : EntrySummaryResponse.From(entry);
    }

    public async ValueTask<EntryPageResponse?> Handle(EntryHistoryQuery query, CancellationToken cancellationToken)
    {
        if (query.DefinitionId is long id && await definitions.GetAsync(query.Owner, id, cancellationToken) is null)
        {
            return null;
        }

        const int size = EntryHistoryQuery.PageSize;
        var page = await entries.ListAsync(
            query.Owner, query.From, query.To, (query.Page - 1) * size, size + 1, cancellationToken);
        return new EntryPageResponse(
            page.Take(size).Select(entry => EntrySummaryResponse.From(entry, query.DefinitionId)).ToArray(),
            page.Count > size);
    }
}
