using CampusGuide.Models;
using LocationModel = CampusGuide.Models.Location;

namespace CampusGuide.Services
{
    /// <summary>
    /// A null implementation of IFirestoreService that returns empty data.
    /// Used for non-Android targets/testing when Firebase is unavailable.
    /// </summary>
    public class NullFirestoreService : IFirestoreService
    {
        public Task<List<LocationModel>> GetAllLocationsAsync() =>
            Task.FromResult(new List<LocationModel>());

        public Task<LocationModel?> GetLocationByIdAsync(string id) =>
            Task.FromResult<LocationModel?>(null);

        public Task<List<LocationModel>> SearchLocationsAsync(string query) =>
            Task.FromResult(new List<LocationModel>());

        public Task<List<EventItem>> GetAllEventsAsync() =>
            Task.FromResult(new List<EventItem>());

        public Task<List<EventItem>> GetUpcomingEventsAsync() =>
            Task.FromResult(new List<EventItem>());

        public Task<List<NotificationItem>> GetNotificationsAsync() =>
            Task.FromResult(new List<NotificationItem>());

        public Task<bool> AddLocationAsync(LocationModel location) =>
            Task.FromResult(false);

        public Task<bool> UpdateLocationAsync(LocationModel location) =>
            Task.FromResult(false);

        public Task<bool> AddLocationsAsync(List<LocationModel> locations) =>
            Task.FromResult(false);

        public Task<bool> AddEventAsync(EventItem eventItem) =>
            Task.FromResult(false);

        public Task<bool> UpdateEventAsync(EventItem eventItem) =>
            Task.FromResult(false);

        public Task<bool> AddEventsAsync(List<EventItem> events) =>
            Task.FromResult(false);

        public Task<bool> AddNotificationsAsync(List<NotificationItem> notifications) =>
            Task.FromResult(false);

        public Task<bool> DeleteAllLocationsAsync() =>
            Task.FromResult(false);

        public Task<bool> DeleteLocationAsync(string id) =>
            Task.FromResult(false);

        public Task<bool> DeleteEventAsync(string id) =>
            Task.FromResult(false);
    }
}
