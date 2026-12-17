using System.Text;
using FairFare.Domain.Entities;
using FairFare.Domain.Models;

namespace FairFare.UI.ViewModels;

public sealed class BalancesViewModel : ViewModelBase
{
    private string _balanceSummary = string.Empty;
    private string _settlementSummary = string.Empty;

    public string BalanceSummary { get => _balanceSummary; private set => SetProperty(ref _balanceSummary, value); }
    public string SettlementSummary { get => _settlementSummary; private set => SetProperty(ref _settlementSummary, value); }

    public void Refresh(TripEvent trip, IReadOnlyList<BalanceEntry> balances, IReadOnlyList<Transfer> transfers)
    {
        BalanceSummary = BuildBalanceSummary(balances);
        SettlementSummary = BuildSettlementSummary(trip, transfers);
    }

    private static string BuildBalanceSummary(IReadOnlyList<BalanceEntry> balances)
    {
        if (balances.Count == 0)
        {
            return "У подорожі ще немає учасників.";
        }

        var builder = new StringBuilder();
        foreach (var balance in balances)
        {
            builder.AppendLine($"{balance.ParticipantName}: {UiText.FormatMoney(balance.Amount)}");
        }

        return builder.ToString();
    }

    private static string BuildSettlementSummary(TripEvent trip, IReadOnlyList<Transfer> transfers)
    {
        if (transfers.Count == 0)
        {
            return "Усі розрахунки завершено. Перекази не потрібні.";
        }

        var builder = new StringBuilder();
        foreach (var transfer in transfers)
        {
            var fromName = trip.Participants.Single(participant => participant.Id == transfer.FromParticipantId).Name;
            var toName = trip.Participants.Single(participant => participant.Id == transfer.ToParticipantId).Name;
            builder.AppendLine($"{fromName} сплачує {UiText.FormatMoney(transfer.Amount)} {toName}.");
        }

        return builder.ToString();
    }
}