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
        bool isAuthorized;

        [ObservableProperty]
        EventItem? selectedEvent;

        [ObservableProperty]
        bool isEditMode;

        [ObservableProperty]
        bool isCreateMode;

        [ObservableProperty]
        string formTitle = "Event";

        [ObservableProperty]
        string eventTitle = string.Empty;

        [ObservableProperty]
        string eventDescription = string.Empty;

        [ObservableProperty]
        string eventLocationId = string.Empty;

        [ObservableProperty]
        DateTime startDate = DateTime.Today;

        [ObservableProperty]
        TimeSpan startTimeOfDay = DateTime.Now.TimeOfDay;

        [ObservableProperty]
        DateTime endDate = DateTime.Today;

        [ObservableProperty]
        TimeSpan endTimeOfDay = DateTime.Now.AddHours(1).TimeOfDay;

        [ObservableProperty]
        bool isPublished;

        [ObservableProperty]
        string errorMessage = string.Empty;

        public ObservableCollection<EventItem> Events { get; } = new();

        public bool IsFormVisible => IsEditMode || IsCreateMode;
        public bool IsListVisible => !IsFormVisible;

        public ICommand LoadEventsCommand { get; }
        public ICommand NewEventCommand { get; }
        public ICommand DeleteEventCommand { get; }
        public ICommand EditEventCommand { get; }
        public ICommand SaveEventCommand { get; }
        public ICommand CancelEditCommand { get; }

        public EventManagementViewModel()
        {
            authorizationService = ServiceHelper.GetRequiredService<IAuthorizationService>();
            firestoreService = ServiceHelper.GetRequiredService<IFirestoreService>();

            LoadEventsCommand = new AsyncRelayCommand(LoadEventsAsync);
            NewEventCommand = new RelayCommand(BeginCreate);
            DeleteEventCommand = new AsyncRelayCommand<EventItem>(DeleteEventAsync);
            EditEventCommand = new RelayCommand<EventItem>(EditEvent);
            SaveEventCommand = new AsyncRelayCommand(SaveEventAsync);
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
            IsAuthorized = await authorizationService.CanManageEventsAsync();

            if (!IsAuthorized)
            {
                ErrorMessage = "You do not have permission to manage events.";
                return;
            }

            await LoadEventsAsync();
        }

        private async Task LoadEventsAsync()
        {
            if (!IsAuthorized)
                return;

            IsBusy = true;
            ErrorMessage = string.Empty;

            try
            {
                var events = await firestoreService.GetAllEventsAsync();

                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    Events.Clear();

                    foreach (var evt in events)
                        Events.Add(evt);
                });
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

        private void BeginCreate()
        {
            ClearForm();
            IsCreateMode = true;
            IsEditMode = false;
            FormTitle = "Add Event";
        }

        private void EditEvent(EventItem? evt)
        {
            if (evt == null)
                return;

            SelectedEvent = evt;
            EventTitle = evt.Title;
            EventDescription = evt.Description;
            EventLocationId = evt.LocationId;
            StartDate = evt.StartTime.Date;
            StartTimeOfDay = evt.StartTime.TimeOfDay;
            EndDate = evt.EndTime.Date;
            EndTimeOfDay = evt.EndTime.TimeOfDay;
            IsPublished = evt.IsPublished;

            IsCreateMode = false;
            IsEditMode = true;
            FormTitle = "Edit Event";
            ErrorMessage = string.Empty;
        }

        private async Task SaveEventAsync()
        {
            if (!IsAuthorized)
            {
                ErrorMessage = "You do not have permission to manage events.";
                return;
            }

            if (string.IsNullOrWhiteSpace(EventTitle))
            {
                ErrorMessage = "Event title is required.";
                return;
            }

            var start = StartDate.Date + StartTimeOfDay;
            var end = EndDate.Date + EndTimeOfDay;

            if (end <= start)
            {
                ErrorMessage = "End time must be after start time.";
                return;
            }

            IsBusy = true;
            ErrorMessage = string.Empty;

            try
            {
                bool result;

                if (IsCreateMode)
                {
                    var newEvent = new EventItem
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Title = EventTitle.Trim(),
                        Description = EventDescription.Trim(),
                        LocationId = EventLocationId.Trim(),
                        StartTime = start,
                        EndTime = end,
                        IsPublished = IsPublished
                    };

                    result = await firestoreService.AddEventAsync(newEvent);

                    if (!result)
                    {
                        ErrorMessage = "Failed to add event to Firestore.";
                        return;
                    }

                    ErrorMessage = "Event added successfully.";
                }
                else
                {
                    if (SelectedEvent == null)
                    {
                        ErrorMessage = "No event selected.";
                        return;
                    }

                    SelectedEvent.Title = EventTitle.Trim();
                    SelectedEvent.Description = EventDescription.Trim();
                    SelectedEvent.LocationId = EventLocationId.Trim();
                    SelectedEvent.StartTime = start;
                    SelectedEvent.EndTime = end;
                    SelectedEvent.IsPublished = IsPublished;

                    result = await firestoreService.UpdateEventAsync(SelectedEvent);

                    if (!result)
                    {
                        ErrorMessage = "Failed to update event in Firestore.";
                        return;
                    }

                    ErrorMessage = "Event updated successfully.";
                }

                CancelEdit(clearMessage: false);
                await LoadEventsAsync();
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
            SelectedEvent = null;
            EventTitle = string.Empty;
            EventDescription = string.Empty;
            EventLocationId = string.Empty;

            var now = DateTime.Now;
            StartDate = now.Date;
            StartTimeOfDay = now.TimeOfDay;
            EndDate = now.Date;
            EndTimeOfDay = now.AddHours(1).TimeOfDay;

            IsPublished = false;
        }

        private async Task DeleteEventAsync(EventItem? evt)
        {
            if (evt == null || !IsAuthorized)
                return;

            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            var confirmed = page != null &&
                await page.DisplayAlertAsync(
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
                var result = await firestoreService.DeleteEventAsync(evt.Id);

                if (!result)
                {
                    ErrorMessage = "Failed to delete event from Firestore.";
                    return;
                }

                await MainThread.InvokeOnMainThreadAsync(() => Events.Remove(evt));
                ErrorMessage = "Event deleted successfully.";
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
