using FairFare.BLL.Interfaces;
using FairFare.BLL.Logging;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;

namespace FairFare.BLL.Services;

public sealed class EventService : IEventService
{
    private readonly IAppLogger _logger;

    public EventService(IAppLogger? logger = null)
    {
        _logger = logger ?? NullAppLogger.Instance;
    }

    public TripEvent CreateEvent(string title)
    {
        var normalizedTitle = string.IsNullOrWhiteSpace(title) ? "Нова подорож" : title.Trim();
        if (normalizedTitle.Length > 200)
        {
            throw new ArgumentException("Trip title must not exceed 200 characters.", nameof(title));
        }

        var tripEvent = new TripEvent
        {
            Title = normalizedTitle,
            IsActive = true
        };

        _logger.Info($"Created trip '{tripEvent.Title}' ({tripEvent.Id}).");
        return tripEvent;
    }

    public void AddParticipant(TripEvent tripEvent, string participantName)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        EnsureActive(tripEvent);

        var name = participantName?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Participant name is required.", nameof(participantName));
        }

        if (name.Length > 150)
        {
            throw new ArgumentException("Participant name must not exceed 150 characters.", nameof(participantName));
        }

        if (tripEvent.Participants.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            _logger.Warn($"Rejected duplicate participant '{name}' in trip '{tripEvent.Title}'.");
            throw new InvalidOperationException("Participant already exists in this trip.");
        }

        tripEvent.Participants.Add(new Participant
        {
            Name = name,
            EventId = tripEvent.Id,
            Event = tripEvent
        });

        _logger.Info($"Added participant '{name}' to trip '{tripEvent.Title}'.");
    }

    public void RemoveParticipant(TripEvent tripEvent, Guid participantId)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        EnsureActive(tripEvent);

        var participant = tripEvent.Participants.SingleOrDefault(p => p.Id == participantId);
        if (participant is null)
        {
            return;
        }

        if (tripEvent.Expenses.Any(expense => expense.PayerId == participantId || expense.Shares.Any(share => share.DebtorId == participantId)))
        {
            _logger.Warn($"Blocked removal of participant '{participant.Name}' linked to expenses.");
            throw new InvalidOperationException("Participant is still linked to an expense and cannot be removed.");
        }

        tripEvent.Participants.Remove(participant);
        _logger.Info($"Removed participant '{participant.Name}' from trip '{tripEvent.Title}'.");
    }

    public void UpdateStatus(TripEvent tripEvent, bool isActive)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        tripEvent.IsActive = isActive;
        _logger.Info($"Updated trip '{tripEvent.Title}' active status to {isActive}.");
    }

    private static void EnsureActive(TripEvent tripEvent)
    {
        if (!tripEvent.IsActive)
        {
            throw new InvalidOperationException("Completed trip cannot be changed.");
        }
    }
}