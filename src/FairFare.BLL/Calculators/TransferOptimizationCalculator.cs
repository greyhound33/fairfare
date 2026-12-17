using FairFare.Domain.Entities;
using FairFare.Domain.Models;

namespace FairFare.BLL.Calculators;

/// <summary>
/// Формування оптимізованої схеми виплат (сценарій 3, етап 3 п. 2.5).
/// Жадібний алгоритм: найбільший боржник розраховується з найбільшим кредитором на суму
/// мінімуму з модулів боргу й кредиту; крок повторюється, доки є незакриті борги.
/// Для n учасників виходить не більше n−1 переказів. Розрахунок ведеться в копійках,
/// тому в результаті немає «хвостів» на кшталт 0.0000001 грн.
/// </summary>
public sealed class TransferOptimizationCalculator
{
    private readonly BalanceCalculator _balanceCalculator;

    public TransferOptimizationCalculator()
        : this(new BalanceCalculator())
    {
    }

    public TransferOptimizationCalculator(BalanceCalculator balanceCalculator)
    {
        _balanceCalculator = balanceCalculator ?? throw new ArgumentNullException(nameof(balanceCalculator));
    }

    public IReadOnlyList<Transfer> Optimize(TripEvent tripEvent)
    {
        ArgumentNullException.ThrowIfNull(tripEvent);
        return Optimize(_balanceCalculator.Calculate(tripEvent));
    }

    /// <summary>
    /// Повертає порожній список, якщо всі баланси нульові (боргів немає).
    /// </summary>
    public IReadOnlyList<Transfer> Optimize(IEnumerable<ParticipantBalance> balances)
    {
        ArgumentNullException.ThrowIfNull(balances);

        var entries = balances.ToList();
        var totalCents = entries.Sum(balance => MoneyMath.ToCents(balance.Balance));

        // Сума всіх балансів має бути нульовою: кожна витрата додає платнику стільки ж,
        // скільки знімає з боржників. Допускаємо лише похибку округлення старих даних (до копійки на учасника).
        if (Math.Abs(totalCents) > entries.Count)
        {
            throw new InvalidOperationException(
                FormattableString.Invariant($"Balances do not sum to zero (difference {MoneyMath.FromCents(totalCents):0.00}); check that expense shares match totals."));
        }

        var debtors = CreateQueue(entries, balance => -MoneyMath.ToCents(balance.Balance));
        var creditors = CreateQueue(entries, balance => MoneyMath.ToCents(balance.Balance));

        var transfers = new List<Transfer>();

        while (debtors.Count > 0 && creditors.Count > 0)
        {
            var debtor = debtors.Dequeue();
            var creditor = creditors.Dequeue();

            var amount = Math.Min(debtor.Cents, creditor.Cents);

            transfers.Add(new Transfer
            {
                FromParticipantId = debtor.ParticipantId,
                ToParticipantId = creditor.ParticipantId,
                Amount = MoneyMath.FromCents(amount)
            });

            Requeue(debtors, debtor with { Cents = debtor.Cents - amount });
            Requeue(creditors, creditor with { Cents = creditor.Cents - amount });
        }

        return transfers;
    }

    private sealed record Party(Guid ParticipantId, string Name, long Cents);

    private static readonly IComparer<Party> LargestFirst = Comparer<Party>.Create((left, right) =>
    {
        var byAmount = right.Cents.CompareTo(left.Cents);
        if (byAmount != 0)
        {
            return byAmount;
        }

        var byName = StringComparer.CurrentCulture.Compare(left.Name, right.Name);
        return byName != 0 ? byName : left.ParticipantId.CompareTo(right.ParticipantId);
    });

    private static PriorityQueue<Party, Party> CreateQueue(
        IEnumerable<ParticipantBalance> balances,
        Func<ParticipantBalance, long> centsSelector)
    {
        var queue = new PriorityQueue<Party, Party>(LargestFirst);

        foreach (var balance in balances)
        {
            var cents = centsSelector(balance);
            if (cents > 0)
            {
                var party = new Party(balance.ParticipantId, balance.ParticipantName, cents);
                queue.Enqueue(party, party);
            }
        }

        return queue;
    }

    private static void Requeue(PriorityQueue<Party, Party> queue, Party party)
    {
        if (party.Cents > 0)
        {
            queue.Enqueue(party, party);
        }
    }
}
