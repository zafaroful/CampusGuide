using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CampusGuide.Services;
using CampusGuide.Models;
using LocationModel = CampusGuide.Models.Location;

namespace CampusGuide.ViewModels.Admin
{
    public partial class AdminDashboardViewModel : BaseViewModel
    {
        private readonly IAuthenticationService authService;
        private readonly IAuthorizationService authorizationService;
        private readonly IFirestoreService firestoreService;

        [ObservableProperty]
        string currentUserName = string.Empty;

        [ObservableProperty]
        string currentUserRole = string.Empty;

        [ObservableProperty]
        bool isAuthorized = false;

        [ObservableProperty]
        int totalLocations = 0;

        [ObservableProperty]
        int totalEvents = 0;

        [ObservableProperty]
        int totalNotifications = 0;

        public ObservableCollection<LocationModel> RecentLocations { get; } = new();
        public ObservableCollection<EventItem> RecentEvents { get; } = new();

        public ICommand LogoutCommand { get; }
        public ICommand RefreshCommand { get; }
        public ICommand ManageLocationsCommand { get; }
        public ICommand ManageEventsCommand { get; }
        public ICommand ManageFavoritesCommand { get; }

        public AdminDashboardViewModel()
        {
            authService = ServiceHelper.GetRequiredService<IAuthenticationService>();
            authorizationService = ServiceHelper.GetRequiredService<IAuthorizationService>();
            firestoreService = ServiceHelper.GetRequiredService<IFirestoreService>();

            LogoutCommand = new AsyncRelayCommand(LogoutAsync);
            RefreshCommand = new AsyncRelayCommand(LoadDashboardDataAsync);
            ManageLocationsCommand = new AsyncRelayCommand(ManageLocationsAsync);
            ManageEventsCommand = new AsyncRelayCommand(ManageEventsAsync);
            ManageFavoritesCommand = new AsyncRelayCommand(ManageFavoritesAsync);
        }

        public async Task InitializeAsync()
        {
            await CheckAuthorizationAsync();
            if (IsAuthorized)
            {
                await LoadDashboardDataAsync();
            }
        }

        private async Task CheckAuthorizationAsync()
        {
            try
            {
                var user = await authService.GetCurrentUserAsync();
                if (user == null)
                {
                    IsAuthorized = false;
                    return;
                }

                CurrentUserName = user.Name;
                CurrentUserRole = user.Role;
                IsAuthorized = await authorizationService.IsAdminAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Authorization check failed: {ex.Message}");
                IsAuthorized = false;
            }
        }

        private async Task LoadDashboardDataAsync()
        {
            if (!IsAuthorized)
                return;

            IsBusy = true;
            try
            {
                // Load locations
                var locations = await firestoreService.GetAllLocationsAsync();
                TotalLocations = locations?.Count ?? 0;

                RecentLocations.Clear();
                if (locations != null)
                {
                    var recent = locations.Take(5).ToList();
                    foreach (var location in recent)
                    {
                        RecentLocations.Add(location);
                    }
                }

                // Load events
                var events = await firestoreService.GetUpcomingEventsAsync();
                TotalEvents = events?.Count ?? 0;

                RecentEvents.Clear();
                if (events != null)
                {
                    var recent = events.Take(5).ToList();
                    foreach (var evt in recent)
                    {
                        RecentEvents.Add(evt);
                    }
                }

                // Load notifications
                var notifications = await firestoreService.GetNotificationsAsync();
                TotalNotifications = notifications?.Count ?? 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error loading dashboard data: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ManageLocationsAsync()
        {
            try
            {
                await Shell.Current.GoToAsync("manage-locations");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Navigation error: {ex.Message}");
                await ShowErrorAsync($"Unable to open Location Management. {ex.Message}");
            }
        }

        private async Task ManageEventsAsync()
        {
            try
            {
                await Shell.Current.GoToAsync("manage-events");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Navigation error: {ex.Message}");
                await ShowErrorAsync($"Unable to open Event Management. {ex.Message}");
            }
        }

        private async Task ManageFavoritesAsync()
        {
            try
            {
                await Shell.Current.GoToAsync("manage-favorites");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Navigation error: {ex.Message}");
                await ShowErrorAsync($"Unable to open Favorites Management. {ex.Message}");
            }
        }

        private async Task LogoutAsync()
        {
            try
            {
                var page = Application.Current?.Windows.FirstOrDefault()?.Page;
                if (page != null)
                {
                    var confirmed = await page.DisplayAlertAsync(
                        "Logout",
                        "Are you sure you want to logout?",
                        "Yes",
                        "No");

                    if (!confirmed)
                        return;
                }

                await authService.LogoutAsync();

                var window = Application.Current?.Windows.FirstOrDefault();
                if (window != null)
                    window.Page = new CampusGuide.Views.Auth.LoginPage();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Logout error: {ex.Message}");
                await ShowErrorAsync($"Logout failed. {ex.Message}");
            }
        }

        private static async Task ShowErrorAsync(string message)
        {
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            if (page != null)
                await page.DisplayAlertAsync("Error", message, "OK");
        }
    }
}
