using Microsoft.Maui.Controls;
using CampusGuide.ViewModels.Admin;

namespace CampusGuide.Views.Admin
{
    public partial class EventManagementPage : ContentPage
    {
        private readonly EventManagementViewModel viewModel;

        public EventManagementPage()
        {
            InitializeComponent();
            viewModel = new EventManagementViewModel();
            BindingContext = viewModel;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await viewModel.InitializeAsync();
        }
    }
}
