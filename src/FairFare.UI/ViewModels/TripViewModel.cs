using System.Collections.ObjectModel;
using System.Windows.Input;
using FairFare.BLL.Interfaces;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;

namespace FairFare.UI.ViewModels;

public sealed class TripViewModel : ViewModelBase
{
    private readonly IEventService _eventService;
    private readonly Func<TripEvent> _getTrip;
    private readonly Func<bool> _saveAndRefresh;
    private readonly Action<string> _setError;
    private readonly Action _clearError;
    private readonly IAppLogger _logger;

    private string _tripTitle = "Weekend in Lviv";
    private string _participantName = string.Empty;
    private string? _selectedParticipant;
    private string _tripSummary = string.Empty;

    public ObservableCollection<string> Participants { get; } = new();

    public string TripTitle { get => _tripTitle; set => SetProperty(ref _tripTitle, value); }
    public string ParticipantName { get => _participantName; set => SetProperty(ref _participantName, value); }
    public string? SelectedParticipant { get => _selectedParticipant; set => SetProperty(ref _selectedParticipant, value); }
    public string TripSummary { get => _tripSummary; private set => SetProperty(ref _tripSummary, value); }

    public ICommand UpdateTripTitleCommand { get; }
    public ICommand AddParticipantCommand { get; }
    public ICommand RemoveParticipantCommand { get; }

    public TripViewModel(
        IEventService eventService,
        Func<TripEvent> getTrip,
        Func<bool> saveAndRefresh,
        Action<string> setError,
        Action clearError,
        IAppLogger logger)
    {
        _eventService = eventService;
        _getTrip = getTrip;
        _saveAndRefresh = saveAndRefresh;
        _setError = setError;
        _clearError = clearError;
        _logger = logger;

        UpdateTripTitleCommand = new RelayCommand(UpdateTripTitle);
        AddParticipantCommand = new RelayCommand(AddParticipant);
        RemoveParticipantCommand = new RelayCommand(RemoveParticipant);
    }

    public void Refresh(TripEvent trip)
    {
        Participants.Clear();
        foreach (var participant in trip.Participants)
        {
            Participants.Add(participant.Name);
        }

        TripTitle = trip.Title;
        TripSummary = BuildTripSummary(trip);
    }

    private static string BuildTripSummary(TripEvent trip)
    {
        var participants = trip.Participants.Select(participant => participant.Name);
        var lines = new List<string>
        {
            $"Trip: {trip.Title}",
            $"Status: {(trip.IsActive ? "Active" : "Completed")}",
            $"Participants: {string.Join(", ", participants)}",
            $"Expenses recorded: {trip.Expenses.Count}",
            $"Route stops: {trip.RouteLocations.Count}"
        };

        return string.Join(Environment.NewLine, lines);
    }

    private void UpdateTripTitle()
    {
        var title = TripTitle.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            _setError("Trip title cannot be empty.");
            return;
        }

        if (title.Length > 200)
        {
            _setError("Trip title must not exceed 200 characters.");
            return;
        }

        _getTrip().Title = title;
        _logger.Info($"Updated trip title to '{title}'.");
        _clearError();
        _saveAndRefresh();
    }

    private void AddParticipant()
    {
        var name = ParticipantName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            _setError("Participant name is required.");
            return;
        }

        try
        {
            _eventService.AddParticipant(_getTrip(), name);
            ParticipantName = string.Empty;
            _clearError();
            _saveAndRefresh();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            _logger.Warn($"AddParticipant validation failed: {ex.Message}");
            _setError(ex.Message);
        }
    }

    private void RemoveParticipant()
    {
        var name = SelectedParticipant;
        if (string.IsNullOrWhiteSpace(name))
        {
            _setError("Select a participant to remove.");
            return;
        }

        var trip = _getTrip();
        var participant = trip.Participants.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (participant is null)
        {
            return;
        }

        try
        {
            _eventService.RemoveParticipant(trip, participant.Id);
            _clearError();
            _saveAndRefresh();
        }
        catch (InvalidOperationException ex)
        {
            _logger.Warn($"RemoveParticipant validation failed: {ex.Message}");
            _setError(ex.Message);
        }
    }
}