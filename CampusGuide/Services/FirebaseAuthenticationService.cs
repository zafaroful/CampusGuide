using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CampusGuide.Models;

namespace CampusGuide.Services
{
    /// <summary>
    /// Firebase Authentication Service using Firebase REST API for email/password authentication.
    /// Handles user login, registration, token management, and session persistence.
    /// </summary>
    public class FirebaseAuthenticationService : IAuthenticationService
    {
        const string ProjectId = "campusguide-d1939";
        const string ApiKey = "AIzaSyAI2w4xEt1N8veN6W-dnlbkj9LtFpAJon8";
        const string DocumentsRoot = $"https://firestore.googleapis.com/v1/projects/{ProjectId}/databases/(default)/documents";
        const string UsersCollection = "users";

        const string SignUpUrl = "https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=";
        const string SignInUrl = "https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key=";
        const string RefreshTokenUrl = "https://securetoken.googleapis.com/v1/token?key=";

        static readonly HttpClient Http = new();
        static readonly SemaphoreSlim AuthLock = new(1, 1);

        private static string? currentIdToken;
        private static string? currentRefreshToken;
        private static string? currentUserId;
        private static DateTime idTokenExpiresUtc;
        private static User? currentUser;

        public FirebaseAuthenticationService()
        {
            Http.DefaultRequestHeaders.Add("X-Android-Package", "com.companyname.campusguide");
            Http.DefaultRequestHeaders.Add("X-Android-Cert", "14FC0872F47A1AF958140D5019CBAA6C1512AEE0");
        }

        /// <summary>
        /// Gets the currently authenticated user
        /// </summary>
        public async Task<User?> GetCurrentUserAsync()
        {
            if (currentUser != null)
                return currentUser;

            if (string.IsNullOrEmpty(currentUserId))
                return null;

            try
            {
                var token = await GetTokenAsync();
                if (string.IsNullOrEmpty(token))
                    return null;

                // Fetch user from Firestore
                using var request = new HttpRequestMessage(HttpMethod.Get, 
                    $"{DocumentsRoot}/users/{currentUserId}");
                await AddAuthorizationAsync(request, token);

                using var response = await Http.SendAsync(request).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var json = JsonNode.Parse(content);
                    var fields = json?["fields"];

                    if (fields != null)
                    {
                        currentUser = new User
                        {
                            UserId = currentUserId,
                            Email = fields["email"]?["stringValue"]?.GetValue<string>() ?? string.Empty,
                            Name = fields["name"]?["stringValue"]?.GetValue<string>() ?? string.Empty,
                            Role = fields["role"]?["stringValue"]?.GetValue<string>() ?? "student",
                            IsActive = fields["isActive"]?["booleanValue"]?.GetValue<bool>() ?? true
                        };
                    }
                }

                return currentUser;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error getting current user: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Checks if a user is currently authenticated
        /// </summary>
        public async Task<bool> IsAuthenticatedAsync()
        {
            if (string.IsNullOrEmpty(currentIdToken) || DateTime.UtcNow >= idTokenExpiresUtc)
            {
                if (!string.IsNullOrEmpty(currentRefreshToken))
                {
                    await RefreshTokenAsync();
                }
                else
                {
                    return false;
                }
            }

            return !string.IsNullOrEmpty(currentIdToken);
        }

        /// <summary>
        /// Logs in a user with email and password
        /// </summary>
        public async Task<(bool Success, string? Message)> LoginAsync(string email, string password)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                return (false, "Email and password are required");

            await AuthLock.WaitAsync().ConfigureAwait(false);
            try
            {
                var body = new JsonObject
                {
                    ["email"] = email,
                    ["password"] = password,
                    ["returnSecureToken"] = true
                };

                using var request = new HttpRequestMessage(HttpMethod.Post, SignInUrl + ApiKey)
                {
                    Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
                };

                using var response = await Http.SendAsync(request).ConfigureAwait(false);
                var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    var errorJson = JsonNode.Parse(content);
                    var errorMsg = errorJson?["error"]?["message"]?.GetValue<string>() ?? "Login failed";

                    if (errorMsg.Contains("EMAIL_NOT_FOUND"))
                        return (false, "Email not found");
                    if (errorMsg.Contains("INVALID_PASSWORD"))
                        return (false, "Invalid password");

                    return (false, errorMsg);
                }

                var json = JsonNode.Parse(content)!;
                currentIdToken = json["idToken"]!.GetValue<string>();
                currentRefreshToken = json["refreshToken"]!.GetValue<string>();
                currentUserId = json["localId"]!.GetValue<string>();
                var expiresIn = long.Parse(json["expiresIn"]!.GetValue<string>());
                idTokenExpiresUtc = DateTime.UtcNow.AddSeconds(expiresIn - 60);
                currentUser = null; // Reset cached user to force reload

                // Save tokens to secure storage
                await SecureStorageHelper.SaveTokensAsync(currentIdToken, currentRefreshToken, currentUserId);

                return (true, null);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Login error: {ex.Message}");
                return (false, $"Login failed: {ex.Message}");
            }
            finally
            {
                AuthLock.Release();
            }
        }

        /// <summary>
        /// Registers a new user with email, password, and name
        /// </summary>
        public async Task<(bool Success, string? Message)> RegisterAsync(string email, string password, string name, string role = "student")
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(name))
                return (false, "All fields are required");

            if (password.Length < 6)
                return (false, "Password must be at least 6 characters");

            await AuthLock.WaitAsync().ConfigureAwait(false);
            try
            {
                // First, create the Firebase Auth user
                var body = new JsonObject
                {
                    ["email"] = email,
                    ["password"] = password,
                    ["returnSecureToken"] = true
                };

                using var request = new HttpRequestMessage(HttpMethod.Post, SignUpUrl + ApiKey)
                {
                    Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
                };

                using var response = await Http.SendAsync(request).ConfigureAwait(false);
                var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    var errorJson = JsonNode.Parse(content);
                    var errorMsg = errorJson?["error"]?["message"]?.GetValue<string>() ?? "Registration failed";

                    if (errorMsg.Contains("EMAIL_EXISTS"))
                        return (false, "Email already exists");

                    return (false, errorMsg);
                }

                var json = JsonNode.Parse(content)!;
                currentIdToken = json["idToken"]!.GetValue<string>();
                currentRefreshToken = json["refreshToken"]!.GetValue<string>();
                currentUserId = json["localId"]!.GetValue<string>();
                var expiresIn = long.Parse(json["expiresIn"]!.GetValue<string>());
                idTokenExpiresUtc = DateTime.UtcNow.AddSeconds(expiresIn - 60);

                // Save tokens
                await SecureStorageHelper.SaveTokensAsync(currentIdToken, currentRefreshToken, currentUserId);

                // Create Firestore user document
                var userId = currentUserId;
                var userBody = new JsonObject
                {
                    ["fields"] = new JsonObject
                    {
                        ["email"] = new JsonObject { ["stringValue"] = email },
                        ["name"] = new JsonObject { ["stringValue"] = name },
                        ["role"] = new JsonObject { ["stringValue"] = role },
                        ["createdAt"] = new JsonObject { ["timestampValue"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ") },
                        ["lastLogin"] = new JsonObject { ["timestampValue"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ") },
                        ["isActive"] = new JsonObject { ["booleanValue"] = true }
                    }
                };

                using var firestoreRequest = new HttpRequestMessage(HttpMethod.Post,
                    $"{DocumentsRoot}/{UsersCollection}?documentId={userId}")
                {
                    Content = new StringContent(userBody.ToJsonString(), Encoding.UTF8, "application/json")
                };
                await AddAuthorizationAsync(firestoreRequest, currentIdToken);

                using var firestoreResponse = await Http.SendAsync(firestoreRequest).ConfigureAwait(false);
                if (!firestoreResponse.IsSuccessStatusCode)
                {
                    System.Diagnostics.Debug.WriteLine($"Failed to create user document in Firestore");
                    return (false, "Registration succeeded but failed to save user data");
                }

                currentUser = new User(email, name, role);
                currentUser.UserId = userId;

                return (true, null);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Registration error: {ex.Message}");
                return (false, $"Registration failed: {ex.Message}");
            }
            finally
            {
                AuthLock.Release();
            }
        }

        /// <summary>
        /// Logs out the current user
        /// </summary>
        public async Task<bool> LogoutAsync()
        {
            try
            {
                currentIdToken = null;
                currentRefreshToken = null;
                currentUserId = null;
                currentUser = null;
                idTokenExpiresUtc = DateTime.MinValue;

                await SecureStorageHelper.ClearTokensAsync();
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Logout error: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Gets the current authentication token
        /// </summary>
        public async Task<string?> GetTokenAsync()
        {
            if (currentIdToken != null && DateTime.UtcNow < idTokenExpiresUtc)
                return currentIdToken;

            if (!string.IsNullOrEmpty(currentRefreshToken))
            {
                await RefreshTokenAsync();
            }

            return currentIdToken;
        }

        /// <summary>
        /// Refreshes the authentication token
        /// </summary>
        public async Task<bool> RefreshTokenAsync()
        {
            if (string.IsNullOrEmpty(currentRefreshToken))
                return false;

            await AuthLock.WaitAsync().ConfigureAwait(false);
            try
            {
                var body = new JsonObject
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = currentRefreshToken
                };

                using var request = new HttpRequestMessage(HttpMethod.Post, RefreshTokenUrl + ApiKey)
                {
                    Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
                };

                using var response = await Http.SendAsync(request).ConfigureAwait(false);
                var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    currentIdToken = null;
                    currentRefreshToken = null;
                    currentUserId = null;
                    currentUser = null;
                    await SecureStorageHelper.ClearTokensAsync();
                    return false;
                }

                var json = JsonNode.Parse(content)!;
                currentIdToken = json["access_token"]!.GetValue<string>();
                currentRefreshToken = json["refresh_token"]!.GetValue<string>();
                var expiresIn = long.Parse(json["expires_in"]!.GetValue<string>());
                idTokenExpiresUtc = DateTime.UtcNow.AddSeconds(expiresIn - 60);

                await SecureStorageHelper.SaveTokensAsync(currentIdToken, currentRefreshToken, currentUserId ?? string.Empty);
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Token refresh error: {ex.Message}");
                return false;
            }
            finally
            {
                AuthLock.Release();
            }
        }

        private static async Task AddAuthorizationAsync(HttpRequestMessage request, string token)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            await Task.CompletedTask;
        }
    }
}
