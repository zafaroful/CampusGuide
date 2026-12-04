using CampusGuide.Models;

namespace CampusGuide.Services
{
    public interface IRoutingService
    {
        Task<NavigationRoute> GetWalkingRouteAsync(
            Coordinates origin,
            Coordinates destination,
            CancellationToken cancellationToken = default);
    }
}
