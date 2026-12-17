using System.Collections.ObjectModel;
using System.Windows.Input;
using FairFare.BLL.Interfaces;
using FairFare.BLL.Logging;
using FairFare.BLL.Services;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;
using FairFare.UI.Views;
using System.Windows;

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
    private bool _isShowingTripDetails;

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
    public ObservableCollection<TripCardViewModel> Trips { get; } = new();
    public TripCardViewModel? SelectedTrip { get; private set; }

    public bool IsShowingTripDetails
    {
        get => _isShowingTripDetails;
        private set
        {
            if (SetProperty(ref _isShowingTripDetails, value))
            {
                OnPropertyChanged(nameof(IsShowingDashboard));
                OnPropertyChanged(nameof(DashboardTitle));
            }
        }
    }
    public bool IsShowingDashboard => !IsShowingTripDetails;
    public string DashboardTitle => IsShowingTripDetails && SelectedTrip is not null
        ? SelectedTrip.Title
        : "Ваші подорожі";

    public ICommand CreateTripCommand { get; }
    public ICommand OpenTripCommand { get; }
    public ICommand ShowDashboardCommand { get; }
    public ICommand NotificationsCommand { get; }
    public ICommand ProfileCommand { get; }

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
        Expenses = new ExpensesViewModel(financialService, () => _trip, SaveAndRefresh, SetError,
            ClearError, OpenExpenseWindow, _logger);
        Balances = new BalancesViewModel();
        Route = new RouteViewModel(routeService, () => _trip, SaveAndRefresh, SetError, ClearError, _logger);
        Report = new ReportViewModel(financialService, reportService, () => _trip, Save, ClearError, _logger);
        CreateTripCommand = new RelayCommand(CreateTrip);
        OpenTripCommand = new RelayCommand(OpenTrip);
        ShowDashboardCommand = new RelayCommand(() => IsShowingTripDetails = false);
        NotificationsCommand = new RelayCommand(ShowNotifications);
        ProfileCommand = new RelayCommand(ShowProfile);

        List<TripEvent> savedTrips;
        try
        {
            savedTrips = Task.Run(() => _storage.LoadAllAsync()).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.Error("Failed to load saved trips from database.", ex);
            ErrorMessage = "Failed to load saved trips from database. Check log file for details.";
            savedTrips = new List<TripEvent>();
        }

        if (savedTrips.Count > 0)
        {
            foreach (var trip in savedTrips)
            {
                Trips.Add(new TripCardViewModel(trip));
            }

            SelectTrip(Trips[0]);
        }
        else
        {
            _trip = _eventService.CreateEvent("Weekend in Lviv");
            SeedDefaultTrip();
            Save();
            Trips.Add(new TripCardViewModel(_trip));
            SelectTrip(Trips[0]);
        }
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

    private void CreateTrip()
    {
        var dialog = new NewTripWindow { Owner = Application.Current.MainWindow };
        if (dialog.ShowDialog() != true)
            return;

        var trip = _eventService.CreateEvent(dialog.TripTitle);
        try
        {
            Task.Run(() => _storage.SaveAsync(trip)).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to create trip '{trip.Title}' ({trip.Id}).", ex);
            SetError("Не вдалося створити подорож. Перевірте журнал програми.");
            return;
        }

        Trips.Add(new TripCardViewModel(trip));
        ClearError();
        SelectTrip(Trips[^1], showDetails: true);
    }

    private void OpenTrip(object? parameter)
    {
        if (parameter is TripCardViewModel trip)
        {
            SelectTrip(trip, showDetails: true);
        }
    }

    private void SelectTrip(TripCardViewModel selectedTrip, bool showDetails = false)
    {
        if (SelectedTrip is not null)
        {
            SelectedTrip.IsSelected = false;
        }

        SelectedTrip = selectedTrip;
        selectedTrip.IsSelected = true;
        _trip = selectedTrip.Trip;
        IsShowingTripDetails = showDetails;
        OnPropertyChanged(nameof(SelectedTrip));
        OnPropertyChanged(nameof(DashboardTitle));
        _logger.Info($"Selected trip '{_trip.Title}' ({_trip.Id}).");
        RefreshAll();
    }

    private static void ShowNotifications() =>
        MessageBox.Show("У вас поки немає сповіщень.", "Сповіщення",
            MessageBoxButton.OK, MessageBoxImage.Information);

    private static void ShowProfile() =>
        MessageBox.Show("Профіль користувача ще не налаштовано.", "Профіль",
            MessageBoxButton.OK, MessageBoxImage.Information);

    private void OpenExpenseWindow()
    {
        var window = new ExpenseWindow(new ExpenseWindowViewModel(_trip))
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (window.ShowDialog() == true)
        {
            ClearError();
            SaveAndRefresh();
        }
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
        foreach (var trip in Trips)
        {
            trip.Refresh();
        }
        OnPropertyChanged(nameof(DashboardTitle));

        var balances = _financialService.CalculateBalances(_trip);
        var transfers = _financialService.OptimizeTransfers(_trip);

        Trip.Refresh(_trip);
        Expenses.Refresh(_trip);
        Balances.Refresh(_trip, balances, transfers);
        Route.Refresh(_trip);
        Report.Refresh(_trip, balances, transfers);
    }
}
