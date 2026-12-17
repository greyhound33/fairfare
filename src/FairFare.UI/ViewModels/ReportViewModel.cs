using System.Text;
using System.Windows.Input;
using FairFare.BLL.Interfaces;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;
using FairFare.Domain.Models;

namespace FairFare.UI.ViewModels;

public sealed class ReportViewModel : ViewModelBase
{
    private readonly IFinancialService _financialService;
    private readonly IReportService _reportService;
    private readonly Func<TripEvent> _getTrip;
    private readonly Func<bool> _save;
    private readonly Action _clearError;
    private readonly IAppLogger _logger;

    private string _reportSummary = string.Empty;

    public string ReportSummary { get => _reportSummary; private set => SetProperty(ref _reportSummary, value); }

    public ICommand GenerateReportCommand { get; }

    public ReportViewModel(
        IFinancialService financialService,
        IReportService reportService,
        Func<TripEvent> getTrip,
        Func<bool> save,
        Action clearError,
        IAppLogger logger)
    {
        _financialService = financialService;
        _reportService = reportService;
        _getTrip = getTrip;
        _save = save;
        _clearError = clearError;
        _logger = logger;

        GenerateReportCommand = new RelayCommand(GenerateReport);
    }

    public void Refresh(TripEvent trip, IReadOnlyList<BalanceEntry> balances, IReadOnlyList<Transfer> transfers)
    {
        ReportSummary = BuildReportSummary(trip, balances, transfers);
    }

    private static string BuildReportSummary(TripEvent trip, IReadOnlyList<BalanceEntry> balances, IReadOnlyList<Transfer> transfers)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Звіт про подорож: {trip.Title}");
        builder.AppendLine($"Створено: {DateTime.Now:dd.MM.yyyy HH:mm}");
        builder.AppendLine();

        foreach (var balance in balances)
        {
            builder.AppendLine($"{balance.ParticipantName}: {UiText.FormatMoney(balance.Amount)}");
        }

        if (transfers.Count == 0)
        {
            builder.AppendLine();
            builder.AppendLine("Немає невиконаних платежів.");
            return builder.ToString();
        }

        builder.AppendLine();
        foreach (var transfer in transfers)
        {
            var fromName = trip.Participants.Single(participant => participant.Id == transfer.FromParticipantId).Name;
            var toName = trip.Participants.Single(participant => participant.Id == transfer.ToParticipantId).Name;
            builder.AppendLine($"{fromName} сплачує {UiText.FormatMoney(transfer.Amount)} {toName}.");
        }

        return builder.ToString();
    }

    private void GenerateReport()
    {
        var trip = _getTrip();
        var balances = _financialService.CalculateBalances(trip);
        var transfers = _financialService.OptimizeTransfers(trip);

        ReportSummary = BuildReportSummary(trip, balances, transfers);
        _reportService.CreateReport(trip, balances, transfers);
        _clearError();
        if (_save())
        {
            _logger.Info($"Saved report for trip '{trip.Title}'.");
        }
    }
}