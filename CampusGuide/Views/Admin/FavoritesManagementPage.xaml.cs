using Microsoft.Maui.Controls;
using CampusGuide.ViewModels.Admin;

namespace CampusGuide.Views.Admin
{
    public partial class FavoritesManagementPage : ContentPage
    {
        private readonly FavoritesManagementViewModel viewModel;

        public FavoritesManagementPage()
        {
            InitializeComponent();
            viewModel = new FavoritesManagementViewModel();
            BindingContext = viewModel;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await viewModel.InitializeAsync();
        }
    }
}
