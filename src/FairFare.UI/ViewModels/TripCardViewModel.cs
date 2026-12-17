using FairFare.Domain.Entities;

namespace FairFare.UI.ViewModels;

public sealed class TripCardViewModel(TripEvent trip) : ViewModelBase
{
    public TripEvent Trip { get; } = trip;
    public string Title => Trip.Title;
    public string Status => Trip.IsActive ? "Активна" : "Завершена";
    public bool IsActive => Trip.IsActive;
    public string Participants => Trip.Participants.Count == 0
        ? "Учасників поки немає"
        : string.Join(", ", Trip.Participants.Select(participant => participant.Name));
    public IReadOnlyList<string> ParticipantInitials => Trip.Participants
        .Take(4)
        .Select(participant => string.Concat(participant.Name
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(name => char.ToUpperInvariant(name[0]))))
        .ToArray();
    public decimal TotalSpent => Trip.Expenses.Sum(expense => expense.TotalAmount);
    public int RouteStopCount => Trip.RouteLocations.Count;

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(Participants));
        OnPropertyChanged(nameof(ParticipantInitials));
        OnPropertyChanged(nameof(TotalSpent));
        OnPropertyChanged(nameof(RouteStopCount));
    }
}
