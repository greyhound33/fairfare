using FairFare.Domain.Entities;
using FairFare.Domain.Models;

namespace FairFare.BLL.Calculators;

/// <summary>
/// Розподіл суми витрати між боржниками (сценарій 2) і перевірка цілісності часток (етап 4, п. 6.2).
/// Усі методи гарантують, що сума часток точно дорівнює сумі витрати з точністю до копійки.
/// </summary>
public sealed class ExpenseShareCalculator
{
    /// <summary>
    /// Ділить суму порівну. Копійки, що не діляться націло, отримують перші боржники в списку
    /// (наприклад, 100 на трьох = 33.34 + 33.33 + 33.33).
    /// </summary>
    public IReadOnlyList<ShareAmount> SplitEqually(decimal totalAmount, IEnumerable<Guid> debtorIds)
    {
        ArgumentNullException.ThrowIfNull(debtorIds);
        EnsureValidTotal(totalAmount);

        var debtors = debtorIds.Distinct().ToList();
        if (debtors.Count == 0)
        {
            throw new ArgumentException("At least one participant must be selected for the split.", nameof(debtorIds));
        }

        return SplitByWeights(totalAmount, debtors.Select(id => new KeyValuePair<Guid, decimal>(id, 1m)));
    }

    /// <summary>
    /// Ділить суму пропорційно вагам (наприклад, 2 порції проти 1). Залишок копійок
    /// розподіляється методом найбільших залишків, тому сума часток завжди дорівнює загальній.
    /// </summary>
    public IReadOnlyList<ShareAmount> SplitByWeights(decimal totalAmount, IEnumerable<KeyValuePair<Guid, decimal>> weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        EnsureValidTotal(totalAmount);

        var entries = weights.ToList();
        EnsureDebtorsPresentAndUnique(entries.Select(entry => entry.Key), nameof(weights));

        if (entries.Any(entry => entry.Value < 0m))
        {
            throw new ArgumentException("Share weights cannot be negative.", nameof(weights));
        }

        var weightSum = entries.Sum(entry => entry.Value);
        if (weightSum <= 0m)
        {
            throw new ArgumentException("At least one share weight must be greater than zero.", nameof(weights));
        }

        var totalCents = MoneyMath.ToCents(totalAmount);

        var shares = entries
            .Select((entry, index) =>
            {
                var exactCents = totalCents * entry.Value / weightSum;
                var baseCents = (long)Math.Floor(exactCents);
                return new { entry.Key, Index = index, Cents = baseCents, Remainder = exactCents - baseCents };
            })
            .ToList();

        var leftoverCents = totalCents - shares.Sum(share => share.Cents);

        var receiversOfExtraCent = shares
            .OrderByDescending(share => share.Remainder)
            .ThenBy(share => share.Index)
            .Take((int)leftoverCents)
            .Select(share => share.Index)
            .ToHashSet();

        return shares
            .Select(share => new ShareAmount(
                share.Key,
                MoneyMath.FromCents(share.Cents + (receiversOfExtraCent.Contains(share.Index) ? 1 : 0))))
            .ToList();
    }

    /// <summary>
    /// Ділить суму за відсотками, які вказав користувач. Відсотки мають бути від 0 до 100,
    /// не більше двох знаків після коми, і в сумі давати рівно 100.
    /// </summary>
    public IReadOnlyList<ShareAmount> SplitByPercentages(decimal totalAmount, IEnumerable<KeyValuePair<Guid, decimal>> percentages)
    {
        ArgumentNullException.ThrowIfNull(percentages);

        var entries = percentages.ToList();

        if (entries.Any(entry => entry.Value < 0m || entry.Value > 100m))
        {
            throw new ArgumentException("Each percentage must be between 0 and 100.", nameof(percentages));
        }

        if (entries.Any(entry => !MoneyMath.HasAtMostTwoDecimals(entry.Value)))
        {
            throw new ArgumentException("Percentage must have at most two decimal places.", nameof(percentages));
        }

        var sum = entries.Sum(entry => entry.Value);
        if (sum != 100m)
        {
            throw new ArgumentException(
                FormattableString.Invariant($"Percentages must add up to 100 (now {sum:0.##})."),
                nameof(percentages));
        }

        return SplitByWeights(totalAmount, entries);
    }

    /// <summary>
    /// Приймає точні суми для кожного боржника, введені користувачем, і перевіряє,
    /// що вони в сумі дають загальну суму витрати.
    /// </summary>
    public IReadOnlyList<ShareAmount> SplitByExactAmounts(decimal totalAmount, IEnumerable<KeyValuePair<Guid, decimal>> amounts)
    {
        ArgumentNullException.ThrowIfNull(amounts);
        EnsureValidTotal(totalAmount);

        var entries = amounts.ToList();
        EnsureDebtorsPresentAndUnique(entries.Select(entry => entry.Key), nameof(amounts));

        if (entries.Any(entry => entry.Value < 0m))
        {
            throw new ArgumentException("Share amount cannot be negative.", nameof(amounts));
        }

        if (entries.Any(entry => !MoneyMath.HasAtMostTwoDecimals(entry.Value)))
        {
            throw new ArgumentException("Share amount must have at most two decimal places.", nameof(amounts));
        }

        var sum = entries.Sum(entry => entry.Value);
        if (sum != totalAmount)
        {
            throw new ArgumentException(
                FormattableString.Invariant($"Sum of shares ({sum:0.00}) must equal the expense total ({totalAmount:0.00})."),
                nameof(amounts));
        }

        return entries.Select(entry => new ShareAmount(entry.Key, entry.Value)).ToList();
    }

    /// <summary>
    /// Створює сутності ExpenseShare для витрати з розрахованих часток.
    /// Частки з нульовою сумою не створюються.
    /// </summary>
    public IReadOnlyList<ExpenseShare> CreateShares(Expense expense, TripEvent tripEvent, IEnumerable<ShareAmount> shares)
    {
        ArgumentNullException.ThrowIfNull(expense);
        ArgumentNullException.ThrowIfNull(tripEvent);
        ArgumentNullException.ThrowIfNull(shares);

        var participants = tripEvent.Participants.ToDictionary(participant => participant.Id);

        return shares
            .Where(share => share.Amount > 0m)
            .Select(share =>
            {
                if (!participants.TryGetValue(share.DebtorId, out var debtor))
                {
                    throw new InvalidOperationException("Every debtor must belong to the trip.");
                }

                return new ExpenseShare
                {
                    ExpenseId = expense.Id,
                    Expense = expense,
                    DebtorId = debtor.Id,
                    Debtor = debtor,
                    OwedAmount = share.Amount
                };
            })
            .ToList();
    }

    /// <summary>
    /// Перевіряє правила цілісності витрати з п. 6.2 документа етапу 4:
    /// TotalAmount &gt; 0, OwedAmount &gt;= 0, сума часток = TotalAmount,
    /// платник і боржники належать до тієї ж події.
    /// </summary>
    public ExpenseValidationResult ValidateShares(Expense expense, TripEvent tripEvent)
    {
        ArgumentNullException.ThrowIfNull(expense);
        ArgumentNullException.ThrowIfNull(tripEvent);

        var participantIds = tripEvent.Participants.Select(participant => participant.Id).ToHashSet();

        if (expense.TotalAmount <= 0m)
        {
            return Invalid("Expense total must be greater than zero.");
        }

        if (!MoneyMath.HasAtMostTwoDecimals(expense.TotalAmount))
        {
            return Invalid("Expense total must have at most two decimal places.");
        }

        if (!participantIds.Contains(expense.PayerId))
        {
            return Invalid("Payer must be an existing participant.");
        }

        if (expense.Shares.Count == 0)
        {
            return Invalid("At least one participant must be selected for the split.");
        }

        if (expense.Shares.Any(share => share.OwedAmount < 0m))
        {
            return Invalid("Share amount cannot be negative.");
        }

        if (expense.Shares.Any(share => !participantIds.Contains(share.DebtorId)))
        {
            return Invalid("Every debtor must belong to the trip.");
        }

        var sharesSum = expense.Shares.Sum(share => share.OwedAmount);
        if (sharesSum != expense.TotalAmount)
        {
            return Invalid(FormattableString.Invariant($"Sum of shares ({sharesSum:0.00}) must equal the expense total ({expense.TotalAmount:0.00})."));
        }

        return new ExpenseValidationResult { IsValid = true, Message = string.Empty };
    }

    private static ExpenseValidationResult Invalid(string message) =>
        new() { IsValid = false, Message = message };

    private static void EnsureValidTotal(decimal totalAmount)
    {
        if (totalAmount <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(totalAmount), "Expense total must be greater than zero.");
        }

        if (!MoneyMath.HasAtMostTwoDecimals(totalAmount))
        {
            throw new ArgumentException("Expense total must have at most two decimal places.", nameof(totalAmount));
        }
    }

    private static void EnsureDebtorsPresentAndUnique(IEnumerable<Guid> debtorIds, string paramName)
    {
        var ids = debtorIds.ToList();

        if (ids.Count == 0)
        {
            throw new ArgumentException("At least one participant must be selected for the split.", paramName);
        }

        if (ids.Distinct().Count() != ids.Count)
        {
            throw new ArgumentException("Each participant can appear in the split only once.", paramName);
        }
    }
}
