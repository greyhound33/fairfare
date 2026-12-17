using FairFare.BLL.Interfaces;
using FairFare.BLL.Logging;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;

namespace FairFare.BLL.Services;

public sealed class RouteService : IRouteService
{
    private readonly IAppLogger _logger;

    public RouteService(IAppLogger? logger = null)
    {
        _logger = logger ?? NullAppLogger.Instance;
    }

    public RouteLocation AddLocation(TripEvent tripEvent, string locationName, int orderIndex)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        if (!tripEvent.IsActive)
        {
            throw new InvalidOperationException("Completed trip cannot be changed.");
        }

        var name = locationName?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Location name is required.", nameof(locationName));
        }

        if (name.Length > 150)
        {
            throw new ArgumentException("Location name must not exceed 150 characters.", nameof(locationName));
        }

        if (orderIndex < 0)
        {
            throw new ArgumentException("Route order must be a positive number.", nameof(orderIndex));
        }

        var nextOrder = orderIndex > 0
            ? orderIndex
            : (tripEvent.RouteLocations.Count == 0 ? 1 : tripEvent.RouteLocations.Max(l => l.OrderIndex) + 1);

        if (tripEvent.RouteLocations.Any(l => l.OrderIndex == nextOrder))
        {
            _logger.Warn($"Rejected duplicate route order {nextOrder} in trip '{tripEvent.Title}'.");
            throw new InvalidOperationException($"Route stop with order {nextOrder} already exists.");
        }

        var routeLocation = new RouteLocation
        {
            LocationName = name,
            OrderIndex = nextOrder,
            EventId = tripEvent.Id,
            Event = tripEvent
        };

        tripEvent.RouteLocations.Add(routeLocation);
        tripEvent.RouteLocations = tripEvent.RouteLocations
            .OrderBy(location => location.OrderIndex)
            .ToList();

        _logger.Info($"Added route location '{name}' (order {nextOrder}) to trip '{tripEvent.Title}'.");
        return routeLocation;
    }

    public IReadOnlyList<RouteLocation> GetOrderedLocations(TripEvent tripEvent)
    {
        if (tripEvent is null)
        {
            throw new ArgumentNullException(nameof(tripEvent));
        }

        return tripEvent.RouteLocations
            .OrderBy(location => location.OrderIndex)
            .ToList();
    }
}