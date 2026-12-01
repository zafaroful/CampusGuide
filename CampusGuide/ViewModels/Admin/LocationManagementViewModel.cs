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
    public partial class LocationManagementViewModel : BaseViewModel
    {
        private readonly IAuthorizationService authorizationService;
        private readonly IFirestoreService firestoreService;

        [ObservableProperty]
        bool isAuthorized = false;

        [ObservableProperty]
        LocationModel? selectedLocation;

        [ObservableProperty]
        bool isEditMode = false;

        [ObservableProperty]
        string locationName = string.Empty;

        [ObservableProperty]
        string locationDescription = string.Empty;

        [ObservableProperty]
        string locationType = string.Empty;

        [ObservableProperty]
        string building = string.Empty;

        [ObservableProperty]
        string floor = string.Empty;

        [ObservableProperty]
        string errorMessage = string.Empty;

        public ObservableCollection<LocationModel> Locations { get; } = new();

        public ICommand LoadLocationsCommand { get; }
        public ICommand DeleteLocationCommand { get; }
        public ICommand EditLocationCommand { get; }
        public ICommand SaveLocationCommand { get; }
        public ICommand CancelEditCommand { get; }

        public LocationManagementViewModel()
        {
            authorizationService = ServiceHelper.GetRequiredService<IAuthorizationService>();
            firestoreService = ServiceHelper.GetRequiredService<IFirestoreService>();

            LoadLocationsCommand = new AsyncRelayCommand(LoadLocationsAsync);
            DeleteLocationCommand = new AsyncRelayCommand<LocationModel>(DeleteLocationAsync);
            EditLocationCommand = new RelayCommand<LocationModel>(EditLocation);
            SaveLocationCommand = new AsyncRelayCommand(SaveLocationAsync);
            CancelEditCommand = new RelayCommand(CancelEdit);
        }

        public async Task InitializeAsync()
        {
            await CheckAuthorizationAsync();
            if (IsAuthorized)
            {
                await LoadLocationsAsync();
            }
        }

        private async Task CheckAuthorizationAsync()
        {
            IsAuthorized = await authorizationService.CanManageLocationsAsync();
        }

        private async Task LoadLocationsAsync()
        {
            if (!IsAuthorized)
                return;

            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                var locations = await firestoreService.GetAllLocationsAsync();
                Locations.Clear();
                if (locations != null)
                {
                    foreach (var location in locations)
                    {
                        Locations.Add(location);
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load locations: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error loading locations: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void EditLocation(LocationModel? location)
        {
            if (location == null)
                return;

            SelectedLocation = location;
            LocationName = location.Name;
            LocationDescription = location.Description;
            LocationType = location.Type;
            Building = location.Building;
            Floor = location.Floor;
            IsEditMode = true;
        }

        private async Task SaveLocationAsync()
        {
            if (string.IsNullOrWhiteSpace(LocationName))
            {
                ErrorMessage = "Location name is required";
                return;
            }

            if (SelectedLocation == null)
            {
                ErrorMessage = "No location selected";
                return;
            }

            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                // Update location properties
                SelectedLocation.Name = LocationName;
                SelectedLocation.Description = LocationDescription;
                SelectedLocation.Type = LocationType;
                SelectedLocation.Building = Building;
                SelectedLocation.Floor = Floor;

                // Note: The current implementation doesn't have an UpdateLocationAsync method
                // This would need to be added to IFirestoreService
                // For now, we'll just update the local collection
                ErrorMessage = "Location updated (local only - UpdateAsync not yet implemented)";

                CancelEdit();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to save location: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error saving location: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void CancelEdit()
        {
            IsEditMode = false;
            SelectedLocation = null;
            LocationName = string.Empty;
            LocationDescription = string.Empty;
            LocationType = string.Empty;
            Building = string.Empty;
            Floor = string.Empty;
            ErrorMessage = string.Empty;
        }

        private async Task DeleteLocationAsync(LocationModel? location)
        {
            if (location == null)
                return;

            // Confirm deletion
            bool confirmed = await Shell.Current.DisplayAlert(
                "Delete Location",
                $"Are you sure you want to delete '{location.Name}'?",
                "Delete",
                "Cancel");

            if (!confirmed)
                return;

            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                var result = await firestoreService.DeleteLocationAsync(location.Id);
                if (result)
                {
                    Locations.Remove(location);
                    ErrorMessage = "Location deleted successfully";
                    // Clear error message after 2 seconds
                    _ = Task.Delay(2000).ContinueWith(_ => ErrorMessage = string.Empty);
                }
                else
                {
                    ErrorMessage = "Failed to delete location";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error deleting location: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error deleting location: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
