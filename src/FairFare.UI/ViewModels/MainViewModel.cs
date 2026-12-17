using FairFare.BLL.Interfaces;
using FairFare.BLL.Logging;
using FairFare.BLL.Services;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;
using System.Windows.Input;

namespace FairFare.UI.ViewModels;

public class MainViewModel : ViewModelBase
{
    private readonly IEventService _eventService;
    private readonly IFinancialService _financialService;
    private readonly IRouteService _routeService;
    private readonly TripStorageService _storage;
    private readonly IAppLogger _logger;

    private TripEvent _trip = null!;
    private string _errorMessage = string.Empty;

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public TripViewModel Trip { get; }
    public ExpensesViewModel Expenses { get; }
    public BalancesViewModel Balances { get; }
    public RouteViewModel Route { get; }
    public ReportViewModel Report { get; }
    public ICommand CreateTripCommand => Trip.CreateTripCommand;

    public MainViewModel(
        IEventService eventService,
        IFinancialService financialService,
        IRouteService routeService,
        IReportService reportService,
        TripStorageService storage,
        IAppLogger? logger = null)
    {
        _eventService = eventService;
        _financialService = financialService;
        _routeService = routeService;
        _storage = storage;
        _logger = logger ?? NullAppLogger.Instance;

        Trip = new TripViewModel(eventService, () => _trip, SaveAndRefresh, SetError, ClearError, _logger);
        Expenses = new ExpensesViewModel(financialService, () => _trip, SaveAndRefresh, SetError, ClearError, _logger);
        Balances = new BalancesViewModel();
        Route = new RouteViewModel(routeService, () => _trip, SaveAndRefresh, SetError, ClearError, _logger);
        Report = new ReportViewModel(financialService, reportService, () => _trip, Save, ClearError, _logger);

        TripEvent? saved = null;
        try
        {
            saved = Task.Run(() => _storage.LoadFirstAsync()).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.Error("Failed to load saved trip from database.", ex);
            ErrorMessage = "Failed to load saved trip from database. Check log file for details.";
        }

        if (saved is not null)
        {
            _trip = saved;
            _logger.Info($"Loaded trip '{_trip.Title}' ({_trip.Id}) from database.");
        }
        else
        {
            _trip = _eventService.CreateEvent(Trip.TripTitle);
            SeedDefaultTrip();
            Save();
        }

        RefreshAll();
    }

    private void SetError(string message) => ErrorMessage = message;
    private void ClearError() => ErrorMessage = string.Empty;

    private bool Save()
    {
        try
        {
            Task.Run(() => _storage.SaveAsync(_trip)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to persist trip '{_trip.Title}' ({_trip.Id}).", ex);
            ErrorMessage = "Failed to save changes to the database. See application log for details.";
            return false;
        }
    }

    private bool SaveAndRefresh()
    {
        var saved = Save();
        RefreshAll();
        return saved;
    }

    private void SeedDefaultTrip()
    {
        foreach (var participantName in new[] { "Anna", "Maksym", "Olena", "Taras" })
        {
            _eventService.AddParticipant(_trip, participantName);
        }

        _routeService.AddLocation(_trip, "Rynok Square", 1);
        _routeService.AddLocation(_trip, "Lychakiv Cemetery", 2);
        _routeService.AddLocation(_trip, "Castle Hill", 3);

        var payerId = _trip.Participants.First().Id;
        _financialService.AddExpense(_trip, "Hotel booking", 360m, payerId, _trip.Participants.Select(p => p.Id));
        _financialService.AddExpense(_trip, "Dinner", 180m, _trip.Participants[1].Id, _trip.Participants.Select(p => p.Id));
    }

    private void RefreshAll()
    {
        var balances = _financialService.CalculateBalances(_trip);
        var transfers = _financialService.OptimizeTransfers(_trip);

        Trip.Refresh(_trip);
        Expenses.Refresh(_trip);
        Balances.Refresh(_trip, balances, transfers);
        Route.Refresh(_trip);
        Report.Refresh(_trip, balances, transfers);
    }
}