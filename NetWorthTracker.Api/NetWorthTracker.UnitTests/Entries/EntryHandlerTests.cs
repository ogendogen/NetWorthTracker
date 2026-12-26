using NetWorthTracker.Application.Entries;
using NetWorthTracker.Domain.Entries;
using NetWorthTracker.Domain.FinancialDefinitions.Interfaces;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.UnitTests.Entries;

public class EntryHandlerTests
{
    [Test]
    [Arguments(21, true)]
    [Arguments(22, false)]
    public async Task GivenSummerMidnightInWarsaw_WhenSaving_ThenDateIsCheckedInLocalTime(int utcHour, bool future)
    {
        var clock = new FixedClock(new DateTimeOffset(2025, 6, 30, utcHour, 0, 0, TimeSpan.Zero));
        var repository = IEntryRepository.Mock();
        var handler = new EntryHandler(repository.Object, IFinancialDefinitionRepository.Mock().Object, clock);
        var owner = Guid.NewGuid();
        var request = new EntryRequest
        {
            EntryDate = new DateOnly(2025, 7, 1),
            Values = [new EntryRequest.Balance { DefinitionId = 12, Amount = 0m }]
        };
        repository.SaveAsync(owner, Any<long?>(), Any<Guid?>(), request.EntryDate, Any<IReadOnlyDictionary<long, decimal>>(), CancellationToken.None)
            .Returns((new NetWorthEntry { UserId = owner }, (EntryFailure?)null));

        var result = await handler.Handle(new SaveEntryCommand(owner, null, request), CancellationToken.None);

        await Assert.That(result.Failure).IsEqualTo(future ? EntryFailure.FutureEntryDate : (EntryFailure?)null);
    }

    [Test]
    public async Task GivenOnlyOneLiability_WhenComputingTotals_ThenAssetsAreZeroAndNetWorthIsNegative()
    {
        var entry = new NetWorthEntry { UserId = Guid.NewGuid() };
        var loan = new FinancialDefinition(entry.UserId, FinancialDefinitionKind.Liability, "Loan", null);
        entry.Record(new DateOnly(2025, 1, 1), [loan], new Dictionary<long, decimal> { [loan.Id] = 12.34m }, DateTimeOffset.UtcNow);

        var summary = EntrySummaryResponse.From(entry);

        await Assert.That(summary.Assets).IsEqualTo(0m);
        await Assert.That(summary.Liabilities).IsEqualTo(12.34m);
        await Assert.That(summary.NetWorth).IsEqualTo(-12.34m);
        await Assert.That(summary.Amount).IsNull();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
