using FairFare.BLL.Interfaces;
using FairFare.BLL.Logging;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;
using FairFare.Domain.Models;
using System.Globalization;

namespace FairFare.BLL.Services;

public sealed class ReportService : IReportService
{
    private readonly IAppLogger _logger;

    public ReportService(IAppLogger? logger = null)
    {
        _logger = logger ?? NullAppLogger.Instance;
    }

    public Report CreateReport(TripEvent tripEvent, IReadOnlyList<BalanceEntry> balances, IReadOnlyList<Transfer> transfers)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        var summary = new List<string>
        {
            $"Звіт про подорож: {tripEvent.Title}",
            $"Учасників: {tripEvent.Participants.Count}",
            $"Витрат: {tripEvent.Expenses.Count}",
            $"Переказів: {transfers.Count}"
        };

        foreach (var balance in balances)
        {
            summary.Add($"{balance.ParticipantName}: {FormatMoney(balance.Amount)}");
        }

        if (transfers.Count > 0)
        {
            foreach (var transfer in transfers)
            {
                var fromName = tripEvent.Participants.Single(participant => participant.Id == transfer.FromParticipantId).Name;
                var toName = tripEvent.Participants.Single(participant => participant.Id == transfer.ToParticipantId).Name;
                summary.Add($"{fromName} переказує {FormatMoney(transfer.Amount)} {toName}.");
            }
        }
        else
        {
            summary.Add("Немає невиконаних платежів.");
        }

        var report = new Report
        {
            EventId = tripEvent.Id,
            Event = tripEvent,
            Title = $"Звіт: {tripEvent.Title}",
            Summary = string.Join(Environment.NewLine, summary),
            CreatedAt = DateTime.UtcNow
        };

        tripEvent.Reports.Add(report);
        _logger.Info($"Generated report '{report.Title}' with {transfers.Count} transfer(s).");
        return report;
    }

    private static string FormatMoney(decimal amount) =>
        $"{amount.ToString("N2", CultureInfo.GetCultureInfo("uk-UA"))} ₴";
}