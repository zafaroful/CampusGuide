using System.Threading.Tasks;
using CampusGuide.Models;

namespace CampusGuide.Services
{
    public interface IAuthenticationService
    {
        /// <summary>
        /// Gets the currently authenticated user
        /// </summary>
        Task<User?> GetCurrentUserAsync();

        /// <summary>
        /// Checks if a user is currently authenticated
        /// </summary>
        Task<bool> IsAuthenticatedAsync();

        /// <summary>
        /// Logs in a user with email and password
        /// </summary>
        Task<(bool Success, string? Message)> LoginAsync(string email, string password);

        /// <summary>
        /// Registers a new user with email, password, and name
        /// </summary>
        Task<(bool Success, string? Message)> RegisterAsync(string email, string password, string name, string role = "student");

        /// <summary>
        /// Logs out the current user
        /// </summary>
        Task<bool> LogoutAsync();

        /// <summary>
        /// Gets the current authentication token
        /// </summary>
        Task<string?> GetTokenAsync();

        /// <summary>
        /// Refreshes the authentication token
        /// </summary>
        Task<bool> RefreshTokenAsync();
    }
}
