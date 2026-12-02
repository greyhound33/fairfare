using FairFare.BLL.Calculators;
using FairFare.Domain.Entities;

namespace FairFare.Tests;

public class BalanceCalculatorTests
{
    private readonly BalanceCalculator _calculator = new();
    private readonly ExpenseShareCalculator _shares = new();

    private static TripEvent CreateTrip(params string[] names)
    {
        var trip = new TripEvent { Title = "Trip" };
        foreach (var name in names)
        {
            trip.Participants.Add(new Participant { Name = name, EventId = trip.Id });
        }

        return trip;
    }

    private void AddEqualExpense(TripEvent trip, Participant payer, decimal total, params Participant[] debtors)
    {
        var expense = new Expense { Description = "Expense", TotalAmount = total, PayerId = payer.Id, Payer = payer, EventId = trip.Id };
        var amounts = _shares.SplitEqually(total, debtors.Select(d => d.Id));
        expense.Shares.AddRange(_shares.CreateShares(expense, trip, amounts));
        trip.Expenses.Add(expense);
    }

    private static ParticipantBalance For(IEnumerable<ParticipantBalance> balances, Participant participant) =>
        balances.Single(balance => balance.ParticipantId == participant.Id);

    [Fact]
    public void Calculate_returns_zero_balances_when_there_are_no_expenses()
    {
        var trip = CreateTrip("Anna", "Maksym");

        var balances = _calculator.Calculate(trip);

        Assert.Equal(2, balances.Count);
        Assert.All(balances, balance =>
        {
            Assert.Equal(0m, balance.TotalPaid);
            Assert.Equal(0m, balance.TotalOwed);
            Assert.True(balance.IsSettled);
        });
    }

    [Fact]
    public void Calculate_balance_is_paid_minus_own_shares()
    {
        var trip = CreateTrip("Anna", "Maksym", "Oleh");
        var (anna, maksym, oleh) = (trip.Participants[0], trip.Participants[1], trip.Participants[2]);

        AddEqualExpense(trip, anna, 90m, anna, maksym, oleh);   // кожен винен по 30
        AddEqualExpense(trip, maksym, 40m, maksym, oleh);       // кожен винен по 20

        var balances = _calculator.Calculate(trip);

        Assert.Equal(new ParticipantBalance(anna.Id, "Anna", 90m, 30m, 60m), For(balances, anna));
        Assert.Equal(new ParticipantBalance(maksym.Id, "Maksym", 40m, 50m, -10m), For(balances, maksym));
        Assert.Equal(new ParticipantBalance(oleh.Id, "Oleh", 0m, 50m, -50m), For(balances, oleh));
        Assert.True(For(balances, anna).IsCreditor);
        Assert.True(For(balances, oleh).IsDebtor);
    }

    [Fact]
    public void Calculate_balances_always_sum_to_zero_with_uneven_splits()
    {
        var trip = CreateTrip("Anna", "Maksym", "Oleh", "Iryna");
        var p = trip.Participants;

        AddEqualExpense(trip, p[0], 100m, p[0], p[1], p[2]);
        AddEqualExpense(trip, p[1], 10.01m, p[0], p[1], p[2], p[3]);
        AddEqualExpense(trip, p[3], 77.77m, p[1], p[2]);

        var balances = _calculator.Calculate(trip);

        Assert.Equal(0m, balances.Sum(balance => balance.Balance));
        Assert.Equal(_calculator.CalculateTripTotal(trip), balances.Sum(balance => balance.TotalPaid));
        Assert.Equal(_calculator.CalculateTripTotal(trip), balances.Sum(balance => balance.TotalOwed));
    }

    [Fact]
    public void Calculate_payer_who_is_not_a_debtor_gets_full_credit()
    {
        var trip = CreateTrip("Anna", "Maksym");
        var (anna, maksym) = (trip.Participants[0], trip.Participants[1]);

        AddEqualExpense(trip, anna, 25.50m, maksym);

        var balances = _calculator.Calculate(trip);

        Assert.Equal(25.50m, For(balances, anna).Balance);
        Assert.Equal(-25.50m, For(balances, maksym).Balance);
    }

    [Fact]
    public void Calculate_orders_balances_by_participant_name()
    {
        var trip = CreateTrip("Oleh", "Anna", "Maksym");

        var balances = _calculator.Calculate(trip);

        Assert.Equal(new[] { "Anna", "Maksym", "Oleh" }, balances.Select(balance => balance.ParticipantName));
    }

    [Fact]
    public void Calculate_rejects_payer_or_debtor_outside_trip()
    {
        var trip = CreateTrip("Anna");
        var anna = trip.Participants[0];

        trip.Expenses.Add(new Expense { Description = "Taxi", TotalAmount = 10m, PayerId = Guid.NewGuid() });
        Assert.Throws<InvalidOperationException>(() => _calculator.Calculate(trip));

        trip.Expenses.Clear();
        var expense = new Expense { Description = "Taxi", TotalAmount = 10m, PayerId = anna.Id };
        expense.Shares.Add(new ExpenseShare { DebtorId = Guid.NewGuid(), OwedAmount = 10m });
        trip.Expenses.Add(expense);
        Assert.Throws<InvalidOperationException>(() => _calculator.Calculate(trip));
    }

    [Fact]
    public void CalculateTripTotal_sums_all_expenses()
    {
        var trip = CreateTrip("Anna", "Maksym");
        var (anna, maksym) = (trip.Participants[0], trip.Participants[1]);

        AddEqualExpense(trip, anna, 120m, anna, maksym);
        AddEqualExpense(trip, maksym, 35.25m, anna, maksym);

        Assert.Equal(155.25m, _calculator.CalculateTripTotal(trip));
    }
}
