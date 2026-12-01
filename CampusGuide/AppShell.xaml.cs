using CampusGuide.Services;
using System.Threading.Tasks;

namespace CampusGuide
{
    public partial class AppShell : Shell
    {
        private IAuthorizationService? authorizationService;
        private IAuthenticationService? authenticationService;

        public AppShell()
        {
            InitializeComponent();

            // Register routes for navigation
            Routing.RegisterRoute("location-details", typeof(Views.Map.LocationDetailsPage));
            Routing.RegisterRoute("event-details", typeof(Views.Events.EventDetailsPage));
            Routing.RegisterRoute("admin/manage-locations", typeof(Views.Admin.LocationManagementPage));
            Routing.RegisterRoute("admin/manage-events", typeof(Views.Admin.EventManagementPage));
            Routing.RegisterRoute("admin/manage-favorites", typeof(Views.Admin.FavoritesManagementPage));
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();

            // Update user info and show/hide admin tab
            await UpdateUserInfoAsync();
            await UpdateAdminTabVisibilityAsync();
        }

        private async Task UpdateUserInfoAsync()
        {
            try
            {
                authenticationService ??= ServiceHelper.GetRequiredService<IAuthenticationService>();
                var user = await authenticationService.GetCurrentUserAsync();

                if (user != null && UserNameLabel != null)
                {
                    UserNameLabel.Text = $"Welcome, {user.Name}";
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error updating user info: {ex.Message}");
            }
        }

        private async Task UpdateAdminTabVisibilityAsync()
        {
            try
            {
                authorizationService ??= ServiceHelper.GetRequiredService<IAuthorizationService>();

                var isAdmin = await authorizationService.IsAdminAsync();

                // Show/hide admin tab based on authorization
                if (AdminTab != null)
                {
                    AdminTab.IsVisible = isAdmin;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error updating admin tab visibility: {ex.Message}");
            }
        }

        private async void OnLogoutClicked(object sender, EventArgs e)
        {
            try
            {
                // Confirm logout
                bool confirmed = await DisplayAlert(
                    "Logout",
                    "Are you sure you want to logout?",
                    "Yes",
                    "No");

                if (!confirmed)
                    return;

                authenticationService ??= ServiceHelper.GetRequiredService<IAuthenticationService>();
                await authenticationService.LogoutAsync();

                // Navigate back to login page
                await Shell.Current.GoToAsync($"//login");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Logout error: {ex.Message}");
                await DisplayAlert("Error", $"Logout failed: {ex.Message}", "OK");
            }
        }
    }
}

