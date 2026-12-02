using FairFare.BLL.Calculators;
using FairFare.Domain.Entities;

namespace FairFare.Tests;

public class ExpenseShareCalculatorTests
{
    private readonly ExpenseShareCalculator _calculator = new();

    private static TripEvent CreateTrip(params string[] names)
    {
        var trip = new TripEvent { Title = "Trip" };
        foreach (var name in names)
        {
            trip.Participants.Add(new Participant { Name = name, EventId = trip.Id });
        }

        return trip;
    }

    private static Guid[] Ids(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();

    [Fact]
    public void SplitEqually_divides_evenly_when_possible()
    {
        var ids = Ids(4);

        var shares = _calculator.SplitEqually(100m, ids);

        Assert.Equal(ids, shares.Select(share => share.DebtorId));
        Assert.All(shares, share => Assert.Equal(25m, share.Amount));
    }

    [Fact]
    public void SplitEqually_gives_leftover_cents_to_first_debtors_and_keeps_exact_total()
    {
        var ids = Ids(3);

        var shares = _calculator.SplitEqually(100m, ids);

        Assert.Equal(new[] { 33.34m, 33.33m, 33.33m }, shares.Select(share => share.Amount));
        Assert.Equal(100m, shares.Sum(share => share.Amount));
    }

    [Theory]
    [InlineData(0.01, 3)]
    [InlineData(0.05, 7)]
    [InlineData(10, 3)]
    [InlineData(999.99, 7)]
    [InlineData(1234567.89, 19)]
    public void SplitEqually_sum_of_shares_always_equals_total(decimal total, int debtorCount)
    {
        var shares = _calculator.SplitEqually(total, Ids(debtorCount));

        Assert.Equal(total, shares.Sum(share => share.Amount));
        Assert.All(shares, share => Assert.Equal(Math.Round(share.Amount, 2), share.Amount));
        Assert.True(shares.Max(share => share.Amount) - shares.Min(share => share.Amount) <= 0.01m);
    }

    [Fact]
    public void SplitEqually_ignores_duplicate_debtors()
    {
        var id = Guid.NewGuid();

        var shares = _calculator.SplitEqually(50m, new[] { id, id });

        var share = Assert.Single(shares);
        Assert.Equal(50m, share.Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void SplitEqually_rejects_non_positive_total(decimal total)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _calculator.SplitEqually(total, Ids(2)));
    }

    [Fact]
    public void SplitEqually_rejects_total_with_more_than_two_decimals()
    {
        Assert.Throws<ArgumentException>(() => _calculator.SplitEqually(10.005m, Ids(2)));
    }

    [Fact]
    public void SplitEqually_rejects_empty_debtor_list()
    {
        Assert.Throws<ArgumentException>(() => _calculator.SplitEqually(10m, Array.Empty<Guid>()));
    }

    [Fact]
    public void SplitByWeights_divides_proportionally()
    {
        var ids = Ids(2);

        var shares = _calculator.SplitByWeights(90m, new Dictionary<Guid, decimal> { [ids[0]] = 2m, [ids[1]] = 1m });

        Assert.Equal(new[] { 60m, 30m }, shares.Select(share => share.Amount));
    }

    [Fact]
    public void SplitByWeights_distributes_leftover_cents_by_largest_remainder()
    {
        var ids = Ids(3);
        var weights = new[]
        {
            new KeyValuePair<Guid, decimal>(ids[0], 1m),
            new KeyValuePair<Guid, decimal>(ids[1], 1m),
            new KeyValuePair<Guid, decimal>(ids[2], 2m)
        };

        // 1001 коп. / 4 = 250.25 коп. на одиницю ваги → 250.25, 250.25, 500.5;
        // після округлення вниз лишається 1 коп., її отримує частка з найбільшим залишком (0.5).
        var shares = _calculator.SplitByWeights(10.01m, weights);

        Assert.Equal(10.01m, shares.Sum(share => share.Amount));
        Assert.Equal(new[] { 2.50m, 2.50m, 5.01m }, shares.Select(share => share.Amount));
    }

    [Fact]
    public void SplitByWeights_allows_zero_weight_for_some_debtors()
    {
        var ids = Ids(2);

        var shares = _calculator.SplitByWeights(40m, new Dictionary<Guid, decimal> { [ids[0]] = 1m, [ids[1]] = 0m });

        Assert.Equal(new[] { 40m, 0m }, shares.Select(share => share.Amount));
    }

    [Fact]
    public void SplitByWeights_rejects_negative_or_all_zero_weights()
    {
        var ids = Ids(2);

        Assert.Throws<ArgumentException>(() =>
            _calculator.SplitByWeights(10m, new Dictionary<Guid, decimal> { [ids[0]] = -1m, [ids[1]] = 2m }));
        Assert.Throws<ArgumentException>(() =>
            _calculator.SplitByWeights(10m, new Dictionary<Guid, decimal> { [ids[0]] = 0m, [ids[1]] = 0m }));
    }

    [Fact]
    public void SplitByWeights_rejects_duplicate_debtors()
    {
        var id = Guid.NewGuid();
        var weights = new[]
        {
            new KeyValuePair<Guid, decimal>(id, 1m),
            new KeyValuePair<Guid, decimal>(id, 1m)
        };

        Assert.Throws<ArgumentException>(() => _calculator.SplitByWeights(10m, weights));
    }

    [Fact]
    public void SplitByPercentages_divides_by_percent_and_keeps_exact_total()
    {
        var ids = Ids(3);

        var shares = _calculator.SplitByPercentages(250m, new Dictionary<Guid, decimal>
        {
            [ids[0]] = 50m,
            [ids[1]] = 30m,
            [ids[2]] = 20m
        });

        Assert.Equal(new[] { 125m, 75m, 50m }, shares.Select(share => share.Amount));
    }

    [Fact]
    public void SplitByPercentages_accepts_equal_split_percentages_with_cents()
    {
        var ids = Ids(3);
        var percentages = _calculator.SplitEqually(100m, ids)
            .Select(share => new KeyValuePair<Guid, decimal>(share.DebtorId, share.Amount));

        var shares = _calculator.SplitByPercentages(100m, percentages);

        Assert.Equal(new[] { 33.34m, 33.33m, 33.33m }, shares.Select(share => share.Amount));
    }

    [Theory]
    [InlineData(50, 40)]
    [InlineData(60, 50)]
    public void SplitByPercentages_rejects_percentages_not_adding_up_to_100(decimal first, decimal second)
    {
        var ids = Ids(2);

        var error = Assert.Throws<ArgumentException>(() =>
            _calculator.SplitByPercentages(100m, new Dictionary<Guid, decimal> { [ids[0]] = first, [ids[1]] = second }));

        Assert.Contains("must add up to 100", error.Message);
    }

    [Fact]
    public void SplitByPercentages_rejects_out_of_range_or_too_precise_percentages()
    {
        var ids = Ids(2);

        Assert.Throws<ArgumentException>(() =>
            _calculator.SplitByPercentages(100m, new Dictionary<Guid, decimal> { [ids[0]] = 120m, [ids[1]] = -20m }));
        Assert.Throws<ArgumentException>(() =>
            _calculator.SplitByPercentages(100m, new Dictionary<Guid, decimal> { [ids[0]] = 33.333m, [ids[1]] = 66.667m }));
    }

    [Fact]
    public void SplitByExactAmounts_accepts_amounts_that_match_total()
    {
        var ids = Ids(3);

        var shares = _calculator.SplitByExactAmounts(100m, new Dictionary<Guid, decimal>
        {
            [ids[0]] = 50m,
            [ids[1]] = 30.5m,
            [ids[2]] = 19.5m
        });

        Assert.Equal(new[] { 50m, 30.5m, 19.5m }, shares.Select(share => share.Amount));
    }

    [Fact]
    public void SplitByExactAmounts_rejects_amounts_that_do_not_match_total()
    {
        var ids = Ids(2);

        var error = Assert.Throws<ArgumentException>(() =>
            _calculator.SplitByExactAmounts(100m, new Dictionary<Guid, decimal> { [ids[0]] = 50m, [ids[1]] = 49.99m }));

        Assert.Contains("must equal the expense total", error.Message);
    }

    [Fact]
    public void SplitByExactAmounts_rejects_negative_amounts_and_extra_decimals()
    {
        var ids = Ids(2);

        Assert.Throws<ArgumentException>(() =>
            _calculator.SplitByExactAmounts(10m, new Dictionary<Guid, decimal> { [ids[0]] = 15m, [ids[1]] = -5m }));
        Assert.Throws<ArgumentException>(() =>
            _calculator.SplitByExactAmounts(10m, new Dictionary<Guid, decimal> { [ids[0]] = 5.005m, [ids[1]] = 4.995m }));
    }

    [Fact]
    public void CreateShares_builds_entities_linked_to_expense_and_skips_zero_amounts()
    {
        var trip = CreateTrip("Anna", "Maksym");
        var anna = trip.Participants[0];
        var maksym = trip.Participants[1];
        var expense = new Expense { TotalAmount = 40m, PayerId = anna.Id, EventId = trip.Id };

        var shares = _calculator.CreateShares(expense, trip, new[]
        {
            new ShareAmount(anna.Id, 40m),
            new ShareAmount(maksym.Id, 0m)
        });

        var share = Assert.Single(shares);
        Assert.Equal(expense.Id, share.ExpenseId);
        Assert.Same(expense, share.Expense);
        Assert.Equal(anna.Id, share.DebtorId);
        Assert.Same(anna, share.Debtor);
        Assert.Equal(40m, share.OwedAmount);
    }

    [Fact]
    public void CreateShares_rejects_debtor_outside_trip()
    {
        var trip = CreateTrip("Anna");
        var expense = new Expense { TotalAmount = 10m, PayerId = trip.Participants[0].Id };

        Assert.Throws<InvalidOperationException>(() =>
            _calculator.CreateShares(expense, trip, new[] { new ShareAmount(Guid.NewGuid(), 10m) }));
    }

    [Fact]
    public void ValidateShares_accepts_consistent_expense()
    {
        var trip = CreateTrip("Anna", "Maksym", "Oleh");
        var expense = new Expense { TotalAmount = 100m, PayerId = trip.Participants[0].Id, EventId = trip.Id };
        var amounts = _calculator.SplitEqually(100m, trip.Participants.Select(p => p.Id));
        expense.Shares.AddRange(_calculator.CreateShares(expense, trip, amounts));

        var result = _calculator.ValidateShares(expense, trip);

        Assert.True(result.IsValid);
        Assert.Equal(string.Empty, result.Message);
    }

    [Fact]
    public void ValidateShares_detects_each_integrity_violation()
    {
        var trip = CreateTrip("Anna", "Maksym");
        var anna = trip.Participants[0];
        var maksym = trip.Participants[1];

        Expense Build(decimal total, Guid payerId, params (Guid DebtorId, decimal Amount)[] shares)
        {
            var expense = new Expense { TotalAmount = total, PayerId = payerId, EventId = trip.Id };
            expense.Shares.AddRange(shares.Select(s => new ExpenseShare { DebtorId = s.DebtorId, OwedAmount = s.Amount }));
            return expense;
        }

        Assert.Equal("Expense total must be greater than zero.",
            _calculator.ValidateShares(Build(0m, anna.Id, (anna.Id, 0m)), trip).Message);
        Assert.Equal("Expense total must have at most two decimal places.",
            _calculator.ValidateShares(Build(1.001m, anna.Id, (anna.Id, 1.001m)), trip).Message);
        Assert.Equal("Payer must be an existing participant.",
            _calculator.ValidateShares(Build(10m, Guid.NewGuid(), (anna.Id, 10m)), trip).Message);
        Assert.Equal("At least one participant must be selected for the split.",
            _calculator.ValidateShares(Build(10m, anna.Id), trip).Message);
        Assert.Equal("Share amount cannot be negative.",
            _calculator.ValidateShares(Build(10m, anna.Id, (anna.Id, 15m), (maksym.Id, -5m)), trip).Message);
        Assert.Equal("Every debtor must belong to the trip.",
            _calculator.ValidateShares(Build(10m, anna.Id, (Guid.NewGuid(), 10m)), trip).Message);
        Assert.Equal("Sum of shares (9.99) must equal the expense total (10.00).",
            _calculator.ValidateShares(Build(10m, anna.Id, (anna.Id, 5m), (maksym.Id, 4.99m)), trip).Message);
    }
}
