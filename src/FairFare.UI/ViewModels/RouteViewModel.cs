using System.Text;
using System.Windows.Input;
using FairFare.BLL.Interfaces;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;

namespace FairFare.UI.ViewModels;

public sealed class RouteViewModel : ViewModelBase
{
    private readonly IRouteService _routeService;
    private readonly Func<TripEvent> _getTrip;
    private readonly Func<bool> _saveAndRefresh;
    private readonly Action<string> _setError;
    private readonly Action _clearError;
    private readonly IAppLogger _logger;

    private string _routeLocationName = "Площа Ринок";
    private string _routeOrder = "1";
    private string _routeSummary = string.Empty;

    public string RouteLocationName { get => _routeLocationName; set => SetProperty(ref _routeLocationName, value); }
    public string RouteOrder { get => _routeOrder; set => SetProperty(ref _routeOrder, value); }
    public string RouteSummary { get => _routeSummary; private set => SetProperty(ref _routeSummary, value); }

    public ICommand AddRouteLocationCommand { get; }

    public RouteViewModel(
        IRouteService routeService,
        Func<TripEvent> getTrip,
        Func<bool> saveAndRefresh,
        Action<string> setError,
        Action clearError,
        IAppLogger logger)
    {
        _routeService = routeService;
        _getTrip = getTrip;
        _saveAndRefresh = saveAndRefresh;
        _setError = setError;
        _clearError = clearError;
        _logger = logger;

        AddRouteLocationCommand = new RelayCommand(AddRouteLocation);
    }

    public void Refresh(TripEvent trip)
    {
        RouteSummary = BuildRouteSummary(trip);
        RouteOrder = (trip.RouteLocations.Count == 0 ? 1 : trip.RouteLocations.Max(l => l.OrderIndex) + 1).ToString();
    }

    private static string BuildRouteSummary(TripEvent trip)
    {
        if (trip.RouteLocations.Count == 0)
        {
            return "У маршруті ще немає зупинок.";
        }

        var builder = new StringBuilder();
        foreach (var location in trip.RouteLocations.OrderBy(l => l.OrderIndex))
        {
            builder.AppendLine($"{location.OrderIndex}. {location.LocationName}");
        }

        return builder.ToString();
    }

    private void AddRouteLocation()
    {
        var locationName = RouteLocationName.Trim();
        if (string.IsNullOrWhiteSpace(locationName))
        {
            _setError("Вкажіть назву місця.");
            return;
        }

        var trip = _getTrip();
        var orderText = RouteOrder.Trim();
        if (!int.TryParse(orderText, out var parsedOrder))
        {
            _setError("Порядок зупинки має бути цілим числом.");
            return;
        }

        try
        {
            _routeService.AddLocation(trip, locationName, parsedOrder);
            RouteLocationName = string.Empty;
            _clearError();
            _saveAndRefresh();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            _logger.Warn($"AddRouteLocation validation failed: {ex.Message}");
            _setError(UiText.LocalizeError(ex.Message));
        }
    }
}