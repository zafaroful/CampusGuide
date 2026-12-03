using Microsoft.Maui.Controls;
using CampusGuide.ViewModels;

namespace CampusGuide.Views.Auth
{
    public partial class LoginPage : ContentPage
    {
        public LoginPage()
        {
            InitializeComponent();
            BindingContext = new LoginViewModel();

            // Set initial UI state
            UpdateUIForMode();
        }

        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();

            var viewModel = BindingContext as LoginViewModel;
            if (viewModel != null)
            {
                // Subscribe to property changes to update UI
                viewModel.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(LoginViewModel.IsLoginMode))
                    {
                        UpdateUIForMode();
                    }
                };
            }
        }

        private void UpdateUIForMode()
        {
            var viewModel = BindingContext as LoginViewModel;
            if (viewModel == null) return;

            if (viewModel.IsLoginMode)
            {
                ModeLabel.Text = "Login";
                NameContainer.IsVisible = false;
                RoleContainer.IsVisible = false;

                ActionButton.Text = "Login";
                ActionButton.Command = viewModel.LoginCommand;

                ToggleButton.Text = "Don't have an account? Register";
            }
            else
            {
                ModeLabel.Text = "Create Account";
                NameContainer.IsVisible = true;
                RoleContainer.IsVisible = true;
                ActionButton.Text = "Register";
                ActionButton.Command = viewModel.RegisterCommand;
                ToggleButton.Text = "Already have an account? Login";
            }
        }
    }
}
