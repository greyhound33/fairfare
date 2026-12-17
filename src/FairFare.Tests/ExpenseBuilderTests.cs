using FairFare.BLL.Calculators;
using FairFare.Domain.Entities;

namespace FairFare.Tests;

public class ExpenseBuilderTests
{
    private readonly ExpenseBuilder _builder = new();

    private static TripEvent CreateTrip(params string[] names)
    {
        var trip = new TripEvent { Title = "Trip" };
        foreach (var name in names)
        {
            trip.Participants.Add(new Participant { Name = name, EventId = trip.Id });
        }

        return trip;
    }

    [Fact]
    public void AddExpense_adds_expense_with_given_shares_to_trip()
    {
        var trip = CreateTrip("Anna", "Maksym");
        var (anna, maksym) = (trip.Participants[0], trip.Participants[1]);

        var expense = _builder.AddExpense(trip, "  Таксі  ", 300m, anna.Id, new[]
        {
            new ShareAmount(anna.Id, 100m),
            new ShareAmount(maksym.Id, 200m)
        });

        Assert.Same(expense, Assert.Single(trip.Expenses));
        Assert.Equal("Таксі", expense.Description);
        Assert.Equal(300m, expense.TotalAmount);
        Assert.Equal(anna.Id, expense.PayerId);
        Assert.Same(anna, expense.Payer);
        Assert.Equal(trip.Id, expense.EventId);
        Assert.Equal(new[] { 100m, 200m }, expense.Shares.Select(share => share.OwedAmount));
        Assert.All(expense.Shares, share => Assert.Equal(expense.Id, share.ExpenseId));
    }

    [Fact]
    public void AddExpense_uses_default_description_when_blank()
    {
        var trip = CreateTrip("Anna");
        var anna = trip.Participants[0];

        var expense = _builder.AddExpense(trip, "   ", 10m, anna.Id, new[] { new ShareAmount(anna.Id, 10m) });

        Assert.Equal("Trip expense", expense.Description);
    }

    [Fact]
    public void AddExpense_rejects_unknown_payer_without_changing_trip()
    {
        var trip = CreateTrip("Anna");

        var error = Assert.Throws<InvalidOperationException>(() =>
            _builder.AddExpense(trip, "Taxi", 10m, Guid.NewGuid(), new[] { new ShareAmount(trip.Participants[0].Id, 10m) }));

        Assert.Equal("Payer must be an existing participant.", error.Message);
        Assert.Empty(trip.Expenses);
    }

    [Fact]
    public void AddExpense_rejects_shares_that_do_not_match_total_without_changing_trip()
    {
        var trip = CreateTrip("Anna", "Maksym");
        var (anna, maksym) = (trip.Participants[0], trip.Participants[1]);

        var error = Assert.Throws<InvalidOperationException>(() =>
            _builder.AddExpense(trip, "Taxi", 100m, anna.Id, new[]
            {
                new ShareAmount(anna.Id, 50m),
                new ShareAmount(maksym.Id, 40m)
            }));

        Assert.Equal("Sum of shares (90.00) must equal the expense total (100.00).", error.Message);
        Assert.Empty(trip.Expenses);
    }

    [Fact]
    public void AddExpense_rejects_non_positive_total_and_empty_shares()
    {
        var trip = CreateTrip("Anna");
        var anna = trip.Participants[0];

        Assert.Throws<InvalidOperationException>(() =>
            _builder.AddExpense(trip, "Taxi", 0m, anna.Id, new[] { new ShareAmount(anna.Id, 0m) }));
        Assert.Throws<InvalidOperationException>(() =>
            _builder.AddExpense(trip, "Taxi", 10m, anna.Id, Array.Empty<ShareAmount>()));
        Assert.Empty(trip.Expenses);
    }

    [Fact]
    public void AddExpense_with_percentage_split_produces_correct_balances()
    {
        var shares = new ExpenseShareCalculator();
        var trip = CreateTrip("Anna", "Maksym", "Oleh");
        var (anna, maksym, oleh) = (trip.Participants[0], trip.Participants[1], trip.Participants[2]);

        var amounts = shares.SplitByPercentages(200m, new Dictionary<Guid, decimal>
        {
            [anna.Id] = 50m,
            [maksym.Id] = 25m,
            [oleh.Id] = 25m
        });
        _builder.AddExpense(trip, "Готель", 200m, anna.Id, amounts);

        var balances = new BalanceCalculator().Calculate(trip);

        Assert.Equal(100m, balances.Single(b => b.ParticipantId == anna.Id).Balance);
        Assert.Equal(-50m, balances.Single(b => b.ParticipantId == maksym.Id).Balance);
        Assert.Equal(-50m, balances.Single(b => b.ParticipantId == oleh.Id).Balance);
    }
}
