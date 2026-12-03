using System;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CampusGuide.Services;

namespace CampusGuide.ViewModels
{
    public partial class LoginViewModel : BaseViewModel
    {
        private readonly IAuthenticationService authService;

        [ObservableProperty]
        string email = string.Empty;

        [ObservableProperty]
        string password = string.Empty;

        [ObservableProperty]
        string errorMessage = string.Empty;

        [ObservableProperty]
        bool isLoginMode = true; // true for login, false for register

        [ObservableProperty]
        string fullName = string.Empty;

        [ObservableProperty]
        string selectedRole = "student";

        public ICommand LoginCommand { get; }
        public ICommand RegisterCommand { get; }
        public ICommand ToggleModeCommand { get; }

        public LoginViewModel()
        {
            authService = ServiceHelper.GetRequiredService<IAuthenticationService>();
            LoginCommand = new AsyncRelayCommand(LoginAsync);
            RegisterCommand = new AsyncRelayCommand(RegisterAsync);
            ToggleModeCommand = new RelayCommand(ToggleMode);
        }

        private async Task LoginAsync()
        {
            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
            {
                ErrorMessage = "Please enter email and password";
                return;
            }

            ErrorMessage = string.Empty;
            IsBusy = true;

            try
            {
                var (success, message) = await authService.LoginAsync(Email, Password);

                if (success)
                {
                    // Clear form and navigate to main app
                    Email = string.Empty;
                    Password = string.Empty;
                    ErrorMessage = string.Empty;

                    // Navigate to AppShell - go to home as root
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        var window = Application.Current?.Windows.FirstOrDefault();

                        if (window != null)
                        {
                            window.Page = new AppShell();
                        }
                    });
                }
                else
                {
                    ErrorMessage = message ?? "Login failed. Please try again.";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"An error occurred: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Login error: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task RegisterAsync()
        {
            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password) || string.IsNullOrWhiteSpace(FullName))
            {
                ErrorMessage = "Please fill all fields";
                return;
            }

            if (Password.Length < 6)
            {
                ErrorMessage = "Password must be at least 6 characters";
                return;
            }

            ErrorMessage = string.Empty;
            IsBusy = true;

            try
            {
                var (success, message) = await authService.RegisterAsync(Email, Password, FullName, SelectedRole);

                if (success)
                {
                    // Clear form and navigate to main app
                    Email = string.Empty;
                    Password = string.Empty;
                    FullName = string.Empty;
                    ErrorMessage = string.Empty;
                    IsLoginMode = true;

                    // Navigate to AppShell - go to home as root
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        var window = Application.Current?.Windows.FirstOrDefault();

                        if (window != null)
                        {
                            window.Page = new AppShell();
                        }
                    });
                }
                else
                {
                    ErrorMessage = message ?? "Registration failed. Please try again.";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"An error occurred: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Registration error: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void ToggleMode()
        {
            IsLoginMode = !IsLoginMode;
            Email = string.Empty;
            Password = string.Empty;
            FullName = string.Empty;
            ErrorMessage = string.Empty;
        }
    }
}
