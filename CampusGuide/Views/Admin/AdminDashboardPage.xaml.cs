using Microsoft.Maui.Controls;
using CampusGuide.ViewModels.Admin;

namespace CampusGuide.Views.Admin
{
    public partial class AdminDashboardPage : ContentPage
    {
        private readonly AdminDashboardViewModel viewModel;

        public AdminDashboardPage()
        {
            InitializeComponent();
            viewModel = new AdminDashboardViewModel();
            BindingContext = viewModel;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await viewModel.InitializeAsync();
        }
    }
}
