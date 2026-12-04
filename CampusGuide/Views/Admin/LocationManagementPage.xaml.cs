using Microsoft.Maui.Controls;
using CampusGuide.ViewModels.Admin;

namespace CampusGuide.Views.Admin
{
    public partial class LocationManagementPage : ContentPage
    {
        private readonly LocationManagementViewModel viewModel;

        public LocationManagementPage()
        {
            InitializeComponent();
            viewModel = new LocationManagementViewModel();
            BindingContext = viewModel;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await viewModel.InitializeAsync();
        }
    }
}
