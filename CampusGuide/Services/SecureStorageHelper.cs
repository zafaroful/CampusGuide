using System.Threading.Tasks;

namespace CampusGuide.Services
{
    /// <summary>
    /// Helper class for securely storing and retrieving authentication tokens and user credentials
    /// </summary>
    public static class SecureStorageHelper
    {
        private const string IdTokenKey = "auth_id_token";
        private const string RefreshTokenKey = "auth_refresh_token";
        private const string UserIdKey = "auth_user_id";

        /// <summary>
        /// Saves authentication tokens to secure storage
        /// </summary>
        public static async Task SaveTokensAsync(string idToken, string refreshToken, string userId)
        {
            try
            {
                await SecureStorage.SetAsync(IdTokenKey, idToken);
                await SecureStorage.SetAsync(RefreshTokenKey, refreshToken);
                await SecureStorage.SetAsync(UserIdKey, userId);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error saving tokens: {ex.Message}");
            }
        }

        /// <summary>
        /// Retrieves the stored ID token
        /// </summary>
        public static async Task<string?> GetIdTokenAsync()
        {
            try
            {
                return await SecureStorage.GetAsync(IdTokenKey);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error retrieving ID token: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Retrieves the stored refresh token
        /// </summary>
        public static async Task<string?> GetRefreshTokenAsync()
        {
            try
            {
                return await SecureStorage.GetAsync(RefreshTokenKey);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error retrieving refresh token: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Retrieves the stored user ID
        /// </summary>
        public static async Task<string?> GetUserIdAsync()
        {
            try
            {
                return await SecureStorage.GetAsync(UserIdKey);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error retrieving user ID: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Clears all stored authentication tokens
        /// </summary>
        public static async Task ClearTokensAsync()
        {
            try
            {
                SecureStorage.Remove(IdTokenKey);
                SecureStorage.Remove(RefreshTokenKey);
                SecureStorage.Remove(UserIdKey);
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error clearing tokens: {ex.Message}");
            }
        }
    }
}
