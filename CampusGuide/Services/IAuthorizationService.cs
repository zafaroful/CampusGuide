using System.Threading.Tasks;

namespace CampusGuide.Services
{
    public interface IAuthorizationService
    {
        /// <summary>
        /// Checks if the current user is an admin
        /// </summary>
        Task<bool> IsAdminAsync();

        /// <summary>
        /// Checks if the current user can manage locations
        /// </summary>
        Task<bool> CanManageLocationsAsync();

        /// <summary>
        /// Checks if the current user can manage events
        /// </summary>
        Task<bool> CanManageEventsAsync();

        /// <summary>
        /// Checks if the current user can manage favorites
        /// </summary>
        Task<bool> CanManageFavoritesAsync();

        /// <summary>
        /// Checks if the current user has a specific role
        /// </summary>
        Task<bool> HasRoleAsync(string role);

        /// <summary>
        /// Gets the current user's role
        /// </summary>
        Task<string?> GetCurrentRoleAsync();

        /// <summary>
        /// Checks if user can perform a specific action
        /// </summary>
        Task<bool> CanPerformActionAsync(string action);
    }
}
