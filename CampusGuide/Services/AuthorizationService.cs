using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CampusGuide.Models;

namespace CampusGuide.Services
{
    /// <summary>
    /// Authorization service implementing role-based access control
    /// Restricts admin features (locations, events, favorites management) to admin users only
    /// </summary>
    public class AuthorizationService : IAuthorizationService
    {
        private readonly IAuthenticationService authService;

        // Define permissions by role
        private static readonly Dictionary<string, HashSet<string>> RolePermissions = new()
        {
            {
                "admin", new HashSet<string>
                {
                    "manage_locations",
                    "manage_events",
                    "manage_favorites",
                    "view_locations",
                    "view_events",
                    "view_favorites",
                    "view_dashboard"
                }
            },
            {
                "student", new HashSet<string>
                {
                    "view_locations",
                    "view_events",
                    "view_favorites"
                }
            },
            {
                "lecturer", new HashSet<string>
                {
                    "view_locations",
                    "view_events",
                    "view_favorites"
                }
            },
            {
                "visitor", new HashSet<string>
                {
                    "view_locations",
                    "view_events"
                }
            }
        };

        public AuthorizationService(IAuthenticationService authService)
        {
            this.authService = authService;
        }

        /// <summary>
        /// Checks if the current user is an admin
        /// </summary>
        public async Task<bool> IsAdminAsync()
        {
            var user = await authService.GetCurrentUserAsync();
            return user?.IsAdmin ?? false;
        }

        /// <summary>
        /// Checks if the current user can manage locations
        /// </summary>
        public async Task<bool> CanManageLocationsAsync()
        {
            return await CanPerformActionAsync("manage_locations");
        }

        /// <summary>
        /// Checks if the current user can manage events
        /// </summary>
        public async Task<bool> CanManageEventsAsync()
        {
            return await CanPerformActionAsync("manage_events");
        }

        /// <summary>
        /// Checks if the current user can manage favorites
        /// </summary>
        public async Task<bool> CanManageFavoritesAsync()
        {
            return await CanPerformActionAsync("manage_favorites");
        }

        /// <summary>
        /// Checks if the current user has a specific role
        /// </summary>
        public async Task<bool> HasRoleAsync(string role)
        {
            var user = await authService.GetCurrentUserAsync();
            return user?.Role == role;
        }

        /// <summary>
        /// Gets the current user's role
        /// </summary>
        public async Task<string?> GetCurrentRoleAsync()
        {
            var user = await authService.GetCurrentUserAsync();
            return user?.Role;
        }

        /// <summary>
        /// Checks if user can perform a specific action based on their role
        /// </summary>
        public async Task<bool> CanPerformActionAsync(string action)
        {
            try
            {
                var role = await GetCurrentRoleAsync();
                if (string.IsNullOrEmpty(role))
                    return false;

                // Return false if role is not in our permission mapping
                if (!RolePermissions.TryGetValue(role, out var permissions))
                    return false;

                return permissions.Contains(action);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error checking authorization: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Helper method to get all permissions for a role
        /// </summary>
        public static HashSet<string>? GetRolePermissions(string role)
        {
            return RolePermissions.TryGetValue(role, out var permissions) ? permissions : null;
        }

        /// <summary>
        /// Helper method to check if a role has a specific permission
        /// </summary>
        public static bool RoleHasPermission(string role, string permission)
        {
            if (!RolePermissions.TryGetValue(role, out var permissions))
                return false;

            return permissions.Contains(permission);
        }
    }
}
