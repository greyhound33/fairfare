using FairFare.BLL.Calculators;
using FairFare.BLL.Interfaces;
using FairFare.BLL.Logging;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;
using FairFare.Domain.Models;

namespace FairFare.BLL.Services;

public sealed class FinancialService : IFinancialService
{
    private readonly IAppLogger _logger;

    public FinancialService(IAppLogger? logger = null)
    {
        _logger = logger ?? NullAppLogger.Instance;
    }

    public ExpenseValidationResult ValidateExpense(TripEvent tripEvent, Guid payerId, decimal totalAmount, IEnumerable<Guid> debtorIds)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        if (debtorIds is null)
        {
            throw new ArgumentNullException(nameof(debtorIds));
        }

        if (!tripEvent.IsActive)
        {
            return new ExpenseValidationResult { IsValid = false, Message = "Completed trip cannot be changed." };
        }

        var debtors = debtorIds.Distinct().ToList();

        if (!tripEvent.Participants.Any(participant => participant.Id == payerId))
        {
            return new ExpenseValidationResult { IsValid = false, Message = "Payer must be an existing participant." };
        }

        if (totalAmount <= 0)
        {
            return new ExpenseValidationResult { IsValid = false, Message = "Expense total must be greater than zero." };
        }

        if (!MoneyMath.HasAtMostTwoDecimals(totalAmount))
        {
            return new ExpenseValidationResult { IsValid = false, Message = "Expense total must have at most two decimal places." };
        }

        if (debtors.Count == 0)
        {
            return new ExpenseValidationResult { IsValid = false, Message = "At least one participant must be selected for the split." };
        }

        if (debtors.Any(debtorId => !tripEvent.Participants.Any(participant => participant.Id == debtorId)))
        {
            return new ExpenseValidationResult { IsValid = false, Message = "Every debtor must belong to the trip." };
        }

        return new ExpenseValidationResult { IsValid = true, Message = string.Empty };
    }

    public Expense AddExpense(TripEvent tripEvent, string description, decimal totalAmount, Guid payerId, IEnumerable<Guid> debtorIds)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        if (debtorIds is null)
        {
            throw new ArgumentNullException(nameof(debtorIds));
        }

        if (!MoneyMath.HasAtMostTwoDecimals(totalAmount))
        {
            throw new ArgumentException("Expense total must have at most two decimal places.", nameof(totalAmount));
        }

        var normalizedDescription = string.IsNullOrWhiteSpace(description) ? "Trip expense" : description.Trim();
        if (normalizedDescription.Length > 200)
        {
            throw new ArgumentException("Expense description must not exceed 200 characters.", nameof(description));
        }

        var debtorList = debtorIds.Distinct().ToList();
        var validation = ValidateExpense(tripEvent, payerId, totalAmount, debtorList);
        if (!validation.IsValid)
        {
            _logger.Warn($"Expense validation failed in trip '{tripEvent.Title}': {validation.Message}");
            throw new InvalidOperationException(validation.Message);
        }

        var payer = tripEvent.Participants.Single(participant => participant.Id == payerId);
        var expense = new Expense
        {
            Description = normalizedDescription,
            TotalAmount = totalAmount,
            PayerId = payerId,
            EventId = tripEvent.Id,
            Event = tripEvent,
            Payer = payer
        };

        var totalCents = (long)decimal.Round(totalAmount * 100m, 0, MidpointRounding.AwayFromZero);
        var count = debtorList.Count;
        var baseCents = totalCents / count;
        var remainderCents = (int)(totalCents % count);

        for (var i = 0; i < count; i++)
        {
            var debtorId = debtorList[i];
            var shareCents = baseCents + (i < remainderCents ? 1 : 0);

            expense.Shares.Add(new ExpenseShare
            {
                ExpenseId = expense.Id,
                Expense = expense,
                DebtorId = debtorId,
                Debtor = tripEvent.Participants.Single(participant => participant.Id == debtorId),
                OwedAmount = shareCents / 100m
            });
        }

        tripEvent.Expenses.Add(expense);
        _logger.Info($"Recorded expense '{expense.Description}' ({expense.TotalAmount:F2}) paid by '{payer.Name}', split across {count} participant(s).");
        return expense;
    }

    public IReadOnlyList<BalanceEntry> CalculateBalances(TripEvent tripEvent)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        var balances = tripEvent.Participants.ToDictionary(participant => participant.Id, _ => 0m);

        foreach (var expense in tripEvent.Expenses)
        {
            if (!balances.ContainsKey(expense.PayerId))
            {
                continue;
            }

            balances[expense.PayerId] += expense.TotalAmount;

            foreach (var share in expense.Shares)
            {
                if (!balances.ContainsKey(share.DebtorId))
                {
                    continue;
                }

                balances[share.DebtorId] -= share.OwedAmount;
            }
        }

        return tripEvent.Participants
            .Select(participant => new BalanceEntry
            {
                ParticipantId = participant.Id,
                ParticipantName = participant.Name,
                Amount = Math.Round(balances[participant.Id], 2, MidpointRounding.AwayFromZero)
            })
            .OrderBy(entry => entry.ParticipantName)
            .ToList();
    }

    public IReadOnlyList<Transfer> OptimizeTransfers(TripEvent tripEvent)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        var balances = CalculateBalances(tripEvent)
            .ToDictionary(entry => entry.ParticipantId, entry => entry.Amount);

        var debtors = balances
            .Where(pair => pair.Value < 0m)
            .ToDictionary(pair => pair.Key, pair => -pair.Value);

        var creditors = balances
            .Where(pair => pair.Value > 0m)
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        var transfers = new List<Transfer>();

        while (debtors.Count > 0 && creditors.Count > 0)
        {
            var debtorId = debtors
                .OrderByDescending(pair => pair.Value)
                .ThenBy(pair => pair.Key)
                .Select(pair => pair.Key)
                .First();

            var creditorId = creditors
                .OrderByDescending(pair => pair.Value)
                .ThenBy(pair => pair.Key)
                .Select(pair => pair.Key)
                .First();

            var transferAmount = Math.Min(debtors[debtorId], creditors[creditorId]);
            if (transferAmount <= 0m)
            {
                break;
            }

            transfers.Add(new Transfer
            {
                FromParticipantId = debtorId,
                ToParticipantId = creditorId,
                Amount = transferAmount
            });

            debtors[debtorId] -= transferAmount;
            creditors[creditorId] -= transferAmount;

            if (debtors[debtorId] <= 0m)
            {
                debtors.Remove(debtorId);
            }

            if (creditors[creditorId] <= 0m)
            {
                creditors.Remove(creditorId);
            }
        }

        return transfers;
    }
}