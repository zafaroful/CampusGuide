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
    public partial class EventManagementViewModel : BaseViewModel
    {
        private readonly IAuthorizationService authorizationService;
        private readonly IFirestoreService firestoreService;

        [ObservableProperty]
        bool isAuthorized = false;

        [ObservableProperty]
        EventItem? selectedEvent;

        [ObservableProperty]
        bool isEditMode = false;

        [ObservableProperty]
        string eventTitle = string.Empty;

        [ObservableProperty]
        string eventDescription = string.Empty;

        [ObservableProperty]
        string eventLocationId = string.Empty;

        [ObservableProperty]
        DateTime startTime = DateTime.Now;

        [ObservableProperty]
        DateTime endTime = DateTime.Now.AddHours(1);

        [ObservableProperty]
        DateTime startDate = DateTime.Today;

        [ObservableProperty]
        TimeSpan startTimeOfDay = DateTime.Now.TimeOfDay;

        [ObservableProperty]
        DateTime endDate = DateTime.Today;

        [ObservableProperty]
        TimeSpan endTimeOfDay = DateTime.Now.AddHours(1).TimeOfDay;

        [ObservableProperty]
        bool isPublished = false;

        [ObservableProperty]
        string errorMessage = string.Empty;

        public ObservableCollection<EventItem> Events { get; } = new();

        public ICommand LoadEventsCommand { get; }
        public ICommand DeleteEventCommand { get; }
        public ICommand EditEventCommand { get; }
        public ICommand SaveEventCommand { get; }
        public ICommand CancelEditCommand { get; }

        public EventManagementViewModel()
        {
            authorizationService = ServiceHelper.GetRequiredService<IAuthorizationService>();
            firestoreService = ServiceHelper.GetRequiredService<IFirestoreService>();

            LoadEventsCommand = new AsyncRelayCommand(LoadEventsAsync);
            DeleteEventCommand = new AsyncRelayCommand<EventItem>(DeleteEventAsync);
            EditEventCommand = new RelayCommand<EventItem>(EditEvent);
            SaveEventCommand = new AsyncRelayCommand(SaveEventAsync);
            CancelEditCommand = new RelayCommand(CancelEdit);
        }

        public async Task InitializeAsync()
        {
            await CheckAuthorizationAsync();
            if (IsAuthorized)
            {
                await LoadEventsAsync();
            }
        }

        private async Task CheckAuthorizationAsync()
        {
            IsAuthorized = await authorizationService.CanManageEventsAsync();
        }

        private async Task LoadEventsAsync()
        {
            if (!IsAuthorized)
                return;

            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                var events = await firestoreService.GetUpcomingEventsAsync();
                Events.Clear();
                if (events != null)
                {
                    foreach (var evt in events)
                    {
                        Events.Add(evt);
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load events: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error loading events: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void EditEvent(EventItem? evt)
        {
            if (evt == null)
                return;

            SelectedEvent = evt;
            EventTitle = evt.Title;
            EventDescription = evt.Description;
            EventLocationId = evt.LocationId;
            StartTime = evt.StartTime;
            EndTime = evt.EndTime;
            StartDate = evt.StartTime.Date;
            StartTimeOfDay = evt.StartTime.TimeOfDay;
            EndDate = evt.EndTime.Date;
            EndTimeOfDay = evt.EndTime.TimeOfDay;
            IsPublished = evt.IsPublished;
            IsEditMode = true;
        }

        private async Task SaveEventAsync()
        {
            StartTime = StartDate.Date + StartTimeOfDay;
            EndTime = EndDate.Date + EndTimeOfDay;

            if (string.IsNullOrWhiteSpace(EventTitle))
            {
                ErrorMessage = "Event title is required";
                return;
            }

            if (SelectedEvent == null)
            {
                ErrorMessage = "No event selected";
                return;
            }

            if (EndTime <= StartTime)
            {
                ErrorMessage = "End time must be after start time";
                return;
            }

            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                // Update event properties
                SelectedEvent.Title = EventTitle;
                SelectedEvent.Description = EventDescription;
                SelectedEvent.LocationId = EventLocationId;
                SelectedEvent.StartTime = StartTime;
                SelectedEvent.EndTime = EndTime;
                SelectedEvent.IsPublished = IsPublished;

                // Note: The current implementation doesn't have an UpdateEventAsync method
                // This would need to be added to IFirestoreService
                // For now, we'll just update the local collection
                ErrorMessage = "Event updated (local only - UpdateAsync not yet implemented)";

                CancelEdit();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to save event: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error saving event: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void CancelEdit()
        {
            IsEditMode = false;
            SelectedEvent = null;
            EventTitle = string.Empty;
            EventDescription = string.Empty;
            EventLocationId = string.Empty;
            StartTime = DateTime.Now;
            EndTime = DateTime.Now.AddHours(1);
            StartDate = StartTime.Date;
            StartTimeOfDay = StartTime.TimeOfDay;
            EndDate = EndTime.Date;
            EndTimeOfDay = EndTime.TimeOfDay;
            IsPublished = false;
            ErrorMessage = string.Empty;
        }

        private async Task DeleteEventAsync(EventItem? evt)
        {
            if (evt == null)
                return;

            // Confirm deletion
            bool confirmed = await Shell.Current.DisplayAlert(
                "Delete Event",
                $"Are you sure you want to delete '{evt.Title}'?",
                "Delete",
                "Cancel");

            if (!confirmed)
                return;

            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                // Note: IFirestoreService doesn't have a delete event method
                // This would need to be added
                ErrorMessage = "Delete functionality not yet implemented";
                System.Diagnostics.Debug.WriteLine("DeleteEvent not implemented in IFirestoreService");
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error deleting event: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error deleting event: {ex}");
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
