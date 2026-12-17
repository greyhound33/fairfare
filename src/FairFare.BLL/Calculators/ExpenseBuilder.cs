using FairFare.Domain.Entities;

namespace FairFare.BLL.Calculators;

/// <summary>
/// Створює витрату з уже розрахованими частками (наприклад, поділ за відсотками)
/// і додає її до подорожі лише після перевірки всіх правил цілісності (етап 4, п. 6.2).
/// </summary>
public sealed class ExpenseBuilder
{
    private readonly ExpenseShareCalculator _shareCalculator;

    public ExpenseBuilder()
        : this(new ExpenseShareCalculator())
    {
    }

    public ExpenseBuilder(ExpenseShareCalculator shareCalculator)
    {
        _shareCalculator = shareCalculator ?? throw new ArgumentNullException(nameof(shareCalculator));
    }

    public Expense AddExpense(
        TripEvent tripEvent,
        string description,
        decimal totalAmount,
        Guid payerId,
        IEnumerable<ShareAmount> shares)
    {
        ArgumentNullException.ThrowIfNull(tripEvent);
        ArgumentNullException.ThrowIfNull(shares);

        var payer = tripEvent.Participants.SingleOrDefault(participant => participant.Id == payerId)
            ?? throw new InvalidOperationException("Payer must be an existing participant.");

        var expense = new Expense
        {
            Description = string.IsNullOrWhiteSpace(description) ? "Trip expense" : description.Trim(),
            TotalAmount = totalAmount,
            PayerId = payer.Id,
            Payer = payer,
            EventId = tripEvent.Id,
            Event = tripEvent
        };

        expense.Shares.AddRange(_shareCalculator.CreateShares(expense, tripEvent, shares));

        var validation = _shareCalculator.ValidateShares(expense, tripEvent);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(validation.Message);
        }

        tripEvent.Expenses.Add(expense);
        return expense;
    }
}
