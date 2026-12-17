using FairFare.BLL.Services;
using FairFare.Domain.Entities;

namespace FairFare.Tests;

public class FinancialServiceSplitTests
{
    [Fact]
    public void AddExpense_splits_uneven_total_into_cents_that_sum_to_total()
    {
        var service = new FinancialService();
        var trip = new TripEvent { Title = "Trip" };
        foreach (var name in new[] { "Anna", "Maksym", "Oleh" })
        {
            trip.Participants.Add(new Participant { Name = name, EventId = trip.Id });
        }

        var expense = service.AddExpense(trip, "Hotel", 100m, trip.Participants[0].Id, trip.Participants.Select(p => p.Id));

        Assert.Equal(new[] { 33.34m, 33.33m, 33.33m }, expense.Shares.Select(share => share.OwedAmount));
        Assert.Equal(100m, expense.Shares.Sum(share => share.OwedAmount));
        Assert.DoesNotContain(service.OptimizeTransfers(trip), transfer => transfer.Amount < 0.01m);
    }

    [Fact]
    public void AddExpense_rejects_total_with_more_than_two_decimals()
    {
        var service = new FinancialService();
        var trip = new TripEvent { Title = "Trip" };
        trip.Participants.Add(new Participant { Name = "Anna", EventId = trip.Id });

        Assert.Throws<ArgumentException>(() =>
            service.AddExpense(trip, "Coffee", 10.005m, trip.Participants[0].Id, new[] { trip.Participants[0].Id }));
        Assert.Empty(trip.Expenses);
    }
}
