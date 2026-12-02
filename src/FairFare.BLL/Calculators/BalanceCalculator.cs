using FairFare.Domain.Entities;

namespace FairFare.BLL.Calculators;

/// <summary>
/// Розрахунок балансів учасників (етап 4, п. 6.3): баланс не зберігається, а обчислюється
/// як сума оплачених витрат мінус сума часток учасника у своїх і чужих витратах.
/// </summary>
public sealed class BalanceCalculator
{
    public IReadOnlyList<ParticipantBalance> Calculate(TripEvent tripEvent)
    {
        ArgumentNullException.ThrowIfNull(tripEvent);

        var paid = tripEvent.Participants.ToDictionary(participant => participant.Id, _ => 0m);
        var owed = tripEvent.Participants.ToDictionary(participant => participant.Id, _ => 0m);

        foreach (var expense in tripEvent.Expenses)
        {
            if (!paid.ContainsKey(expense.PayerId))
            {
                throw new InvalidOperationException(
                    $"Payer of expense '{expense.Description}' does not belong to the trip.");
            }

            paid[expense.PayerId] += expense.TotalAmount;

            foreach (var share in expense.Shares)
            {
                if (!owed.ContainsKey(share.DebtorId))
                {
                    throw new InvalidOperationException(
                        $"Debtor of expense '{expense.Description}' does not belong to the trip.");
                }

                owed[share.DebtorId] += share.OwedAmount;
            }
        }

        return tripEvent.Participants
            .Select(participant =>
            {
                var totalPaid = MoneyMath.Round(paid[participant.Id]);
                var totalOwed = MoneyMath.Round(owed[participant.Id]);
                return new ParticipantBalance(
                    participant.Id,
                    participant.Name,
                    totalPaid,
                    totalOwed,
                    totalPaid - totalOwed);
            })
            .OrderBy(balance => balance.ParticipantName, StringComparer.CurrentCulture)
            .ThenBy(balance => balance.ParticipantId)
            .ToList();
    }

    /// <summary>
    /// Загальна сума всіх витрат подорожі.
    /// </summary>
    public decimal CalculateTripTotal(TripEvent tripEvent)
    {
        ArgumentNullException.ThrowIfNull(tripEvent);
        return MoneyMath.Round(tripEvent.Expenses.Sum(expense => expense.TotalAmount));
    }
}
