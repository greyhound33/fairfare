using FairFare.BLL.Calculators;
using FairFare.Domain.Entities;
using FairFare.Domain.Models;

namespace FairFare.Tests;

public class TransferOptimizationCalculatorTests
{
    private readonly TransferOptimizationCalculator _calculator = new();
    private readonly ExpenseShareCalculator _shares = new();

    private static ParticipantBalance Balance(string name, decimal amount) =>
        new(Guid.NewGuid(), name, amount > 0 ? amount : 0m, amount < 0 ? -amount : 0m, amount);

    /// <summary>
    /// Застосовує перекази до балансів і перевіряє, що після них усі борги закрито.
    /// </summary>
    private static void AssertSettlesAllDebts(IReadOnlyList<ParticipantBalance> balances, IReadOnlyList<Transfer> transfers)
    {
        var remaining = balances.ToDictionary(balance => balance.ParticipantId, balance => balance.Balance);

        foreach (var transfer in transfers)
        {
            Assert.True(transfer.Amount > 0m);
            Assert.Equal(Math.Round(transfer.Amount, 2), transfer.Amount);
            remaining[transfer.FromParticipantId] += transfer.Amount;
            remaining[transfer.ToParticipantId] -= transfer.Amount;
        }

        Assert.All(remaining.Values, value => Assert.Equal(0m, value));
    }

    [Fact]
    public void Optimize_returns_empty_list_when_everyone_is_settled()
    {
        var balances = new[] { Balance("Anna", 0m), Balance("Maksym", 0m) };

        Assert.Empty(_calculator.Optimize(balances));
    }

    [Fact]
    public void Optimize_returns_empty_list_for_trip_without_expenses()
    {
        var trip = new TripEvent();
        trip.Participants.Add(new Participant { Name = "Anna" });

        Assert.Empty(_calculator.Optimize(trip));
    }

    [Fact]
    public void Optimize_single_debt_produces_single_transfer()
    {
        var anna = Balance("Anna", 50m);
        var maksym = Balance("Maksym", -50m);

        var transfer = Assert.Single(_calculator.Optimize(new[] { anna, maksym }));

        Assert.Equal(maksym.ParticipantId, transfer.FromParticipantId);
        Assert.Equal(anna.ParticipantId, transfer.ToParticipantId);
        Assert.Equal(50m, transfer.Amount);
    }

    [Fact]
    public void Optimize_largest_debtor_pays_largest_creditor_first()
    {
        var anna = Balance("Anna", 70m);
        var iryna = Balance("Iryna", 30m);
        var maksym = Balance("Maksym", -20m);
        var oleh = Balance("Oleh", -80m);
        var balances = new[] { anna, iryna, maksym, oleh };

        var transfers = _calculator.Optimize(balances);

        Assert.Equal(3, transfers.Count);
        Assert.Equal((oleh.ParticipantId, anna.ParticipantId, 70m), (transfers[0].FromParticipantId, transfers[0].ToParticipantId, transfers[0].Amount));
        Assert.Equal((maksym.ParticipantId, iryna.ParticipantId, 20m), (transfers[1].FromParticipantId, transfers[1].ToParticipantId, transfers[1].Amount));
        Assert.Equal((oleh.ParticipantId, iryna.ParticipantId, 10m), (transfers[2].FromParticipantId, transfers[2].ToParticipantId, transfers[2].Amount));
        AssertSettlesAllDebts(balances, transfers);
    }

    [Fact]
    public void Optimize_uses_at_most_n_minus_one_transfers()
    {
        var random = new Random(42);

        for (var round = 0; round < 200; round++)
        {
            var count = random.Next(2, 21);
            var amounts = Enumerable.Range(0, count - 1).Select(_ => random.Next(-50000, 50000) / 100m).ToList();
            amounts.Add(-amounts.Sum());
            var balances = amounts.Select((amount, index) => Balance($"P{index:00}", amount)).ToList();

            var transfers = _calculator.Optimize(balances);

            Assert.True(transfers.Count <= count - 1, $"{transfers.Count} transfers for {count} participants");
            AssertSettlesAllDebts(balances, transfers);
        }
    }

    [Fact]
    public void Optimize_is_deterministic_for_equal_amounts()
    {
        var anna = Balance("Anna", 10m);
        var bohdan = Balance("Bohdan", 10m);
        var maksym = Balance("Maksym", -10m);
        var oleh = Balance("Oleh", -10m);

        var first = _calculator.Optimize(new[] { bohdan, oleh, anna, maksym });
        var second = _calculator.Optimize(new[] { maksym, anna, oleh, bohdan });

        Assert.Equal(
            first.Select(t => (t.FromParticipantId, t.ToParticipantId, t.Amount)),
            second.Select(t => (t.FromParticipantId, t.ToParticipantId, t.Amount)));
        Assert.Equal(maksym.ParticipantId, first[0].FromParticipantId);
        Assert.Equal(anna.ParticipantId, first[0].ToParticipantId);
    }

    [Fact]
    public void Optimize_rejects_balances_that_do_not_sum_to_zero()
    {
        var balances = new[] { Balance("Anna", 100m), Balance("Maksym", -50m) };

        Assert.Throws<InvalidOperationException>(() => _calculator.Optimize(balances));
    }

    [Fact]
    public void Optimize_trip_with_uneven_split_has_no_fractional_leftovers()
    {
        var trip = new TripEvent { Title = "Карпати" };
        foreach (var name in new[] { "Anna", "Maksym", "Oleh" })
        {
            trip.Participants.Add(new Participant { Name = name, EventId = trip.Id });
        }

        var (anna, maksym, oleh) = (trip.Participants[0], trip.Participants[1], trip.Participants[2]);
        var expense = new Expense { Description = "Готель", TotalAmount = 100m, PayerId = anna.Id, EventId = trip.Id };
        expense.Shares.AddRange(_shares.CreateShares(expense, trip, _shares.SplitEqually(100m, new[] { anna.Id, maksym.Id, oleh.Id })));
        trip.Expenses.Add(expense);

        var transfers = _calculator.Optimize(trip);

        Assert.Equal(2, transfers.Count);
        Assert.All(transfers, transfer => Assert.Equal(anna.Id, transfer.ToParticipantId));
        Assert.Equal(66.66m, transfers.Sum(transfer => transfer.Amount));
        Assert.All(transfers, transfer => Assert.Equal(33.33m, transfer.Amount));
    }
}
