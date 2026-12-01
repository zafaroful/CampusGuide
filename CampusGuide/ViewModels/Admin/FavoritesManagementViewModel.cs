using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CampusGuide.Services;
using CampusGuide.Models;

namespace CampusGuide.ViewModels.Admin
{
    public partial class FavoritesManagementViewModel : BaseViewModel
    {
        private readonly IAuthorizationService authorizationService;
        private readonly IFavoritesService favoritesService;
        private readonly IFirestoreService firestoreService;

        [ObservableProperty]
        bool isAuthorized = false;

        [ObservableProperty]
        FavoriteItem? selectedFavorite;

        [ObservableProperty]
        string errorMessage = string.Empty;

        public ObservableCollection<FavoriteItem> AllFavorites { get; } = new();
        public ObservableCollection<FavoriteItem> UserFavorites { get; } = new();

        public ICommand LoadFavoritesCommand { get; }
        public ICommand DeleteFavoriteCommand { get; }
        public ICommand ClearAllCommand { get; }

        public FavoritesManagementViewModel()
        {
            authorizationService = ServiceHelper.GetRequiredService<IAuthorizationService>();
            favoritesService = ServiceHelper.GetRequiredService<IFavoritesService>();
            firestoreService = ServiceHelper.GetRequiredService<IFirestoreService>();

            LoadFavoritesCommand = new AsyncRelayCommand(LoadFavoritesAsync);
            DeleteFavoriteCommand = new AsyncRelayCommand<FavoriteItem>(DeleteFavoriteAsync);
            ClearAllCommand = new AsyncRelayCommand(ClearAllFavoritesAsync);
        }

        public async Task InitializeAsync()
        {
            await CheckAuthorizationAsync();
            if (IsAuthorized)
            {
                await LoadFavoritesAsync();
            }
        }

        private async Task CheckAuthorizationAsync()
        {
            IsAuthorized = await authorizationService.CanManageFavoritesAsync();
        }

        private async Task LoadFavoritesAsync()
        {
            if (!IsAuthorized)
                return;

            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                // Load all locations and mark which are favorites
                var locations = await firestoreService.GetAllLocationsAsync();
                var userFavorites = await favoritesService.GetFavoritesAsync();

                AllFavorites.Clear();
                UserFavorites.Clear();

                if (locations != null)
                {
                    foreach (var location in locations)
                    {
                        var isFavorite = userFavorites?.Any(f => f.LocationId == location.Id) ?? false;

                        var favorable = new FavoriteItem
                        {
                            Id = location.Id,
                            LocationId = location.Id,
                            Name = location.Name,
                            Description = location.Description,
                            Type = location.Type,
                            Building = location.Building,
                            Floor = location.Floor
                        };

                        AllFavorites.Add(favorable);
                        if (isFavorite)
                        {
                            UserFavorites.Add(favorable);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load favorites: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error loading favorites: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task DeleteFavoriteAsync(FavoriteItem? favorite)
        {
            if (favorite == null)
                return;

            // Confirm deletion
            bool confirmed = await Shell.Current.DisplayAlert(
                "Remove Favorite",
                $"Are you sure you want to remove '{favorite.Name}' from favorites?",
                "Remove",
                "Cancel");

            if (!confirmed)
                return;

            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                await favoritesService.RemoveFavoriteAsync(favorite.LocationId);
                UserFavorites.Remove(favorite);
                ErrorMessage = "Favorite removed successfully";

                // Clear error message after 2 seconds
                _ = Task.Delay(2000).ContinueWith(_ => ErrorMessage = string.Empty);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error removing favorite: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error removing favorite: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ClearAllFavoritesAsync()
        {
            if (UserFavorites.Count == 0)
            {
                ErrorMessage = "No favorites to clear";
                return;
            }

            // Confirm clear all
            bool confirmed = await Shell.Current.DisplayAlert(
                "Clear All Favorites",
                $"Are you sure you want to remove all {UserFavorites.Count} favorites?",
                "Clear All",
                "Cancel");

            if (!confirmed)
                return;

            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                var favoritesToRemove = UserFavorites.ToList();
                foreach (var favorite in favoritesToRemove)
                {
                    await favoritesService.RemoveFavoriteAsync(favorite.LocationId);
                    UserFavorites.Remove(favorite);
                }

                ErrorMessage = "All favorites cleared successfully";
                _ = Task.Delay(2000).ContinueWith(_ => ErrorMessage = string.Empty);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error clearing favorites: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error clearing favorites: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
