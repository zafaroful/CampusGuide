using System;
using System.Collections.ObjectModel;
using System.Globalization;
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
        bool isAuthorized;

        [ObservableProperty]
        LocationModel? selectedLocation;

        [ObservableProperty]
        bool isEditMode;

        [ObservableProperty]
        bool isCreateMode;

        [ObservableProperty]
        string formTitle = "Location";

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
        string qrCodeId = string.Empty;

        [ObservableProperty]
        string latitude = string.Empty;

        [ObservableProperty]
        string longitude = string.Empty;

        [ObservableProperty]
        bool isVisible = true;

        [ObservableProperty]
        string errorMessage = string.Empty;

        public ObservableCollection<LocationModel> Locations { get; } = new();

        public bool IsFormVisible => IsEditMode || IsCreateMode;
        public bool IsListVisible => !IsFormVisible;

        public ICommand LoadLocationsCommand { get; }
        public ICommand NewLocationCommand { get; }
        public ICommand DeleteLocationCommand { get; }
        public ICommand EditLocationCommand { get; }
        public ICommand SaveLocationCommand { get; }
        public ICommand CancelEditCommand { get; }

        public LocationManagementViewModel()
        {
            authorizationService = ServiceHelper.GetRequiredService<IAuthorizationService>();
            firestoreService = ServiceHelper.GetRequiredService<IFirestoreService>();

            LoadLocationsCommand = new AsyncRelayCommand(LoadLocationsAsync);
            NewLocationCommand = new RelayCommand(BeginCreate);
            DeleteLocationCommand = new AsyncRelayCommand<LocationModel>(DeleteLocationAsync);
            EditLocationCommand = new RelayCommand<LocationModel>(EditLocation);
            SaveLocationCommand = new AsyncRelayCommand(SaveLocationAsync);
            CancelEditCommand = new RelayCommand(CancelEdit);
        }

        partial void OnIsEditModeChanged(bool value)
        {
            OnPropertyChanged(nameof(IsFormVisible));
            OnPropertyChanged(nameof(IsListVisible));
        }

        partial void OnIsCreateModeChanged(bool value)
        {
            OnPropertyChanged(nameof(IsFormVisible));
            OnPropertyChanged(nameof(IsListVisible));
        }

        public async Task InitializeAsync()
        {
            IsAuthorized = await authorizationService.CanManageLocationsAsync();

            if (!IsAuthorized)
            {
                ErrorMessage = "You do not have permission to manage locations.";
                return;
            }

            await LoadLocationsAsync();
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

                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    Locations.Clear();

                    foreach (var location in locations.OrderBy(l => l.Name))
                        Locations.Add(location);
                });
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

        private void BeginCreate()
        {
            ClearForm();
            IsCreateMode = true;
            IsEditMode = false;
            FormTitle = "Add Location";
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
            QrCodeId = location.QrCodeId;
            Latitude = location.Coordinates.Latitude.ToString(CultureInfo.InvariantCulture);
            Longitude = location.Coordinates.Longitude.ToString(CultureInfo.InvariantCulture);
            IsVisible = location.IsVisible;

            IsCreateMode = false;
            IsEditMode = true;
            FormTitle = "Edit Location";
            ErrorMessage = string.Empty;
        }

        private async Task SaveLocationAsync()
        {
            if (!IsAuthorized)
            {
                ErrorMessage = "You do not have permission to manage locations.";
                return;
            }

            if (string.IsNullOrWhiteSpace(LocationName))
            {
                ErrorMessage = "Location name is required.";
                return;
            }

            if (!TryParseCoordinate(Latitude, out var latitudeValue) ||
                !TryParseCoordinate(Longitude, out var longitudeValue))
            {
                ErrorMessage = "Latitude and longitude must be valid numbers.";
                return;
            }

            if (latitudeValue < -90 || latitudeValue > 90)
            {
                ErrorMessage = "Latitude must be between -90 and 90.";
                return;
            }

            if (longitudeValue < -180 || longitudeValue > 180)
            {
                ErrorMessage = "Longitude must be between -180 and 180.";
                return;
            }

            IsBusy = true;
            ErrorMessage = string.Empty;

            try
            {
                bool result;

                if (IsCreateMode)
                {
                    var newLocation = new LocationModel
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Name = LocationName.Trim(),
                        Description = LocationDescription.Trim(),
                        Type = LocationType.Trim(),
                        Building = Building.Trim(),
                        Floor = Floor.Trim(),
                        QrCodeId = QrCodeId.Trim(),
                        Coordinates = new Coordinates
                        {
                            Latitude = latitudeValue,
                            Longitude = longitudeValue
                        },
                        IsVisible = IsVisible
                    };

                    result = await firestoreService.AddLocationAsync(newLocation);

                    if (!result)
                    {
                        ErrorMessage = "Failed to add location to Firestore.";
                        return;
                    }

                    ErrorMessage = "Location added successfully.";
                }
                else
                {
                    if (SelectedLocation == null)
                    {
                        ErrorMessage = "No location selected.";
                        return;
                    }

                    SelectedLocation.Name = LocationName.Trim();
                    SelectedLocation.Description = LocationDescription.Trim();
                    SelectedLocation.Type = LocationType.Trim();
                    SelectedLocation.Building = Building.Trim();
                    SelectedLocation.Floor = Floor.Trim();
                    SelectedLocation.QrCodeId = QrCodeId.Trim();
                    SelectedLocation.Coordinates = new Coordinates
                    {
                        Latitude = latitudeValue,
                        Longitude = longitudeValue
                    };
                    SelectedLocation.IsVisible = IsVisible;

                    result = await firestoreService.UpdateLocationAsync(SelectedLocation);

                    if (!result)
                    {
                        ErrorMessage = "Failed to update location in Firestore.";
                        return;
                    }

                    ErrorMessage = "Location updated successfully.";
                }

                CancelEdit(clearMessage: false);
                await LoadLocationsAsync();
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
            CancelEdit(clearMessage: true);
        }

        private void CancelEdit(bool clearMessage)
        {
            IsEditMode = false;
            IsCreateMode = false;
            ClearForm();

            if (clearMessage)
                ErrorMessage = string.Empty;
        }

        private void ClearForm()
        {
            SelectedLocation = null;
            LocationName = string.Empty;
            LocationDescription = string.Empty;
            LocationType = string.Empty;
            Building = string.Empty;
            Floor = string.Empty;
            QrCodeId = string.Empty;
            Latitude = string.Empty;
            Longitude = string.Empty;
            IsVisible = true;
        }

        private async Task DeleteLocationAsync(LocationModel? location)
        {
            if (location == null || !IsAuthorized)
                return;

            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            var confirmed = page != null &&
                await page.DisplayAlertAsync(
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

                if (!result)
                {
                    ErrorMessage = "Failed to delete location from Firestore.";
                    return;
                }

                await MainThread.InvokeOnMainThreadAsync(() => Locations.Remove(location));
                ErrorMessage = "Location deleted successfully.";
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

        private static bool TryParseCoordinate(string value, out double result)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                result = 0;
                return true;
            }

            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) ||
                   double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out result);
        }
    }
}
