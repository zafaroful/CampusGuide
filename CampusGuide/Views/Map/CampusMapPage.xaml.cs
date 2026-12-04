using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using CampusGuide.ViewModels.Map;
using CampusGuide.Services;
using CampusGuide.Models;
using CampusGuide.Views.Controls;
using System.Diagnostics;
using LocationModel = CampusGuide.Models.Location;

namespace CampusGuide.Views.Map
{
    [QueryProperty(nameof(FocusLocationId), "focusId")]
    public partial class CampusMapPage : ContentPage
    {
        private CampusMapViewModel? _viewModel;
        private Microsoft.Maui.Controls.Maps.Map? _map;
        private string _currentFilter = "All";
        private Entry? _searchEntry;
        private Label? _selectionSummaryLabel;
        private string? _focusLocationId;
        private readonly List<(string Type, CategoryChip Chip)> _filterChips = new();
        private readonly IRoutingService? _routingService;
        private CancellationTokenSource? _navigationCts;
        private LocationModel? _navigationDestination;
        private Microsoft.Maui.Devices.Sensors.Location? _currentGpsLocation;
        private Label? _navigationInfoLabel;
        private Microsoft.Maui.Controls.Maps.Polyline? _activeRoutePolyline;
        private int _currentStepIndex;

        public string? FocusLocationId
        {
            get => _focusLocationId;
            set => _focusLocationId = value is null ? null : Uri.UnescapeDataString(value);
        }

        public CampusMapPage()
        {
            Debug.WriteLine("==== CampusMapPage (Map View) Constructor Started ====");

            try
            {
                _viewModel = ServiceHelper.GetService<CampusMapViewModel>();
                _routingService = ServiceHelper.GetService<IRoutingService>();

                if (_viewModel == null)
                {
                    Debug.WriteLine("ERROR: CampusMapViewModel not found in DI container!");
                    _viewModel = new CampusMapViewModel();
                }
                else
                {
                    Debug.WriteLine("SUCCESS: CampusMapViewModel obtained from DI");
                }

                BindingContext = _viewModel;
                Title = "Campus Map";

                // Subscribe to ViewModel property changes to know when data is loaded
                if (_viewModel != null)
                {
                    _viewModel.PropertyChanged += ViewModel_PropertyChanged;
                }

                InitializeMap();
                Debug.WriteLine("==== CampusMapPage Constructor Completed Successfully ====");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ERROR in CampusMapPage Constructor: {ex.GetType().Name}: {ex.Message}");
                Debug.WriteLine($"StackTrace: {ex.StackTrace}");
                throw;
            }
        }

        private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            // When MapPins or ClusterPins changes, refresh the map display
            if (e.PropertyName == nameof(CampusMapViewModel.MapPins) || e.PropertyName == nameof(CampusMapViewModel.ClusterPins))
            {
                Debug.WriteLine($"*** VIEWMODEL MAPPINS CHANGED *** Refreshing map pins");
                MainThread.BeginInvokeOnMainThread(() => RefreshMapPins());
            }
        }

        private void InitializeMap()
        {
            try
            {
                Debug.WriteLine("InitializeMap() started");
                // Create main layout with Grid for proper layout zones
                var mainLayout = new Grid
                {
                    Padding = 0,
                    RowSpacing = 0,
                    ColumnSpacing = 0,
                    RowDefinitions =
                    {
                        new RowDefinition { Height = GridLength.Auto },     // Header
                        new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Map (fill space)
                        new RowDefinition { Height = GridLength.Auto },     // Controls
                        new RowDefinition { Height = GridLength.Auto }      // Info label
                    }
                };

                Debug.WriteLine("Grid layout created");
                // Header with title
            var headerLayout = new VerticalStackLayout
            {
                Padding = new Thickness(16, 12),
                BackgroundColor = (Color)Application.Current!.Resources["MapBackground"],
                Spacing = 12
            };


            var mapErrorLabel = new Label
            {
                FontSize = 14,
                TextColor = Color.Parse("#FFB3B3"),
                HorizontalOptions = LayoutOptions.Center,
                HorizontalTextAlignment = TextAlignment.Center,
                InputTransparent = true  // Don't intercept touches
            };
            mapErrorLabel.SetBinding(Label.TextProperty, "ErrorMessage");
            mapErrorLabel.SetBinding(IsVisibleProperty, "HasError");
            headerLayout.Add(mapErrorLabel);

            // Search entry
            _searchEntry = new Entry
            {
                Placeholder = "Search campus locations...",
                BackgroundColor = Colors.Transparent,
                TextColor = (Color)Application.Current!.Resources["MapTextPrimary"],
                PlaceholderColor = (Color)Application.Current!.Resources["MapTextSecondary"],
                VerticalOptions = LayoutOptions.Center,
                HorizontalOptions = LayoutOptions.Fill
            };
            SemanticProperties.SetDescription(_searchEntry, "Search campus locations");
            _searchEntry.TextChanged += OnSearchTextChanged;

            var clearSearchButton = new Button
            {
                Text = "✕",
                BackgroundColor = Colors.Transparent,
                TextColor = (Color)Application.Current!.Resources["MapTextSecondary"],
                FontSize = 14,
                Padding = new Thickness(8, 0),
                MinimumWidthRequest = 44,
                MinimumHeightRequest = 44,
                IsVisible = false
            };
            SemanticProperties.SetDescription(clearSearchButton, "Clear search");
            clearSearchButton.Clicked += (s, e) => _searchEntry.Text = string.Empty;
            _searchEntry.TextChanged += (s, e) => clearSearchButton.IsVisible = !string.IsNullOrEmpty(e.NewTextValue);

            var searchGrid = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = GridLength.Auto },
                    new ColumnDefinition { Width = GridLength.Star },
                    new ColumnDefinition { Width = GridLength.Auto }
                },
                ColumnSpacing = 8,
                Padding = new Thickness(12, 0)
            };
            searchGrid.Add(new Label
            {
                Text = "🔎",
                FontSize = 16,
                VerticalOptions = LayoutOptions.Center,
                InputTransparent = true
            }, 0, 0);
            searchGrid.Add(_searchEntry, 1, 0);
            searchGrid.Add(clearSearchButton, 2, 0);

            var searchCard = new Border
            {
                Content = searchGrid,
                BackgroundColor = (Color)Application.Current!.Resources["MapCard"],
                Stroke = (Color)Application.Current!.Resources["MapBorder"],
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 12 },
                Padding = new Thickness(0),
                MinimumHeightRequest = 48
            };
            headerLayout.Add(searchCard);

            // Filter buttons layout
            var filterButtonsLayout = new FlexLayout
            {
                Direction = FlexDirection.Row,
                Wrap = FlexWrap.Wrap,
                JustifyContent = FlexJustify.Start
            };

            foreach (var filterType in new[] { "All", "library", "cafeteria", "sports", "lab", "auditorium", "health" })
            {
                var filterChip = CreateFilterButton(filterType);
                filterChip.Margin = new Thickness(0, 0, 8, 8);
                filterButtonsLayout.Add(filterChip);
            }

            headerLayout.Add(new Label
            {
                Text = "Filter by Type:",
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                TextColor = (Color)Application.Current!.Resources["MapTextSecondary"],
                Margin = new Thickness(0, 4, 0, 0),
                InputTransparent = true  // Don't intercept touches
            });
            headerLayout.Add(filterButtonsLayout);

            // Collapsible details panel (building filter and legends)
            var detailsLayout = new VerticalStackLayout
            {
                Spacing = 8,
                Margin = new Thickness(0, 10, 0, 0),
                IsVisible = false
            };

            var toggleDetailsButton = new Button
            {
                Text = "Show building filter & legend ⌄",
                BackgroundColor = (Color)Application.Current!.Resources["MapCard"],
                BorderColor = (Color)Application.Current!.Resources["MapBorder"],
                BorderWidth = 1,
                TextColor = (Color)Application.Current!.Resources["MapTextPrimary"],
                FontSize = 14,
                CornerRadius = 12,
                Margin = new Thickness(0, 4, 0, 0),
                MinimumHeightRequest = 44
            };
            SemanticProperties.SetDescription(toggleDetailsButton, "Show or hide building filter and legend");
            toggleDetailsButton.Clicked += (s, e) =>
            {
                detailsLayout.IsVisible = !detailsLayout.IsVisible;
                toggleDetailsButton.Text = detailsLayout.IsVisible
                    ? "Hide building filter & legend ⌃"
                    : "Show building filter & legend ⌄";
            };
            headerLayout.Add(toggleDetailsButton);

            detailsLayout.Add(new Label
            {
                Text = "Filter by Building:",
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                TextColor = (Color)Application.Current!.Resources["MapTextSecondary"],
                InputTransparent = true  // Don't intercept touches
            });

            var buildingScrollLayout = new HorizontalStackLayout
            {
                Spacing = 8,
                HorizontalOptions = LayoutOptions.Fill
            };

            var buildingScrollView = new ScrollView
            {
                Content = buildingScrollLayout,
                Orientation = ScrollOrientation.Horizontal,
                HorizontalOptions = LayoutOptions.Fill,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Never
            };

            var buildingScrollTap = new TapGestureRecognizer();
            buildingScrollTap.Tapped += (s, e) =>
            {
                if (_viewModel != null)
                {
                    _viewModel.SelectBuildingCommand.Execute(null);
                    RefreshMapPins();
                    UpdateSelectionSummary();
                }
            };
            buildingScrollView.GestureRecognizers.Add(buildingScrollTap);

            // Add "All Buildings" button
            var allBuildingsButton = CreateBuildingButton(null);
            buildingScrollLayout.Add(allBuildingsButton);

            // Bind buildings to buttons (will be updated when buildings load)
            if (_viewModel?.Buildings != null)
            {
                foreach (var building in _viewModel.Buildings)
                {
                    var buildingButton = CreateBuildingButton(building);
                    buildingScrollLayout.Add(buildingButton);
                }
            }

            detailsLayout.Add(buildingScrollView);
            headerLayout.Add(detailsLayout);

            var legendTitle = new Label
            {
                Text = "Pin categories",
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                TextColor = (Color)Application.Current!.Resources["MapTextSecondary"],
                Margin = new Thickness(0, 4, 0, 0),
                InputTransparent = true
            };
            detailsLayout.Add(legendTitle);

            var legendLayout = new FlexLayout
            {
                Direction = FlexDirection.Row,
                Wrap = FlexWrap.Wrap,
                JustifyContent = FlexJustify.Start
            };

            foreach (var (categoryName, categoryColorKey) in new[]
            {
                ("Library", "LibraryColor"),
                ("Cafeteria", "CafeteriaColor"),
                ("Sports", "SportsColor"),
                ("Lab", "LabColor"),
                ("Auditorium", "AuditoriumColor"),
                ("Health", "HealthColor")
            })
            {
                var legendItem = new HorizontalStackLayout
                {
                    Spacing = 6,
                    Margin = new Thickness(0, 0, 14, 6),
                    InputTransparent = true
                };
                legendItem.Add(new BoxView
                {
                    CornerRadius = 5,
                    WidthRequest = 10,
                    HeightRequest = 10,
                    Color = (Color)Application.Current!.Resources[categoryColorKey],
                    VerticalOptions = LayoutOptions.Center
                });
                legendItem.Add(new Label
                {
                    Text = categoryName,
                    FontSize = 12,
                    TextColor = (Color)Application.Current!.Resources["MapTextPrimary"],
                    VerticalOptions = LayoutOptions.Center
                });
                legendLayout.Add(legendItem);
            }
            detailsLayout.Add(legendLayout);

            // Building legend
            if (_viewModel?.Buildings != null && _viewModel.Buildings.Count > 0)
            {
                var buildingLegendLabel = new Label
                {
                    FontSize = 12,
                    TextColor = (Color)Application.Current!.Resources["MapTextSecondary"],
                    Margin = new Thickness(0, 4, 0, 0),
                    LineBreakMode = LineBreakMode.WordWrap,
                    InputTransparent = true  // Don't intercept touches
                };

                // Create building legend text
                var buildingLegendText = "Buildings: " + string.Join(" • ", _viewModel.Buildings.Select(b => $"{b.Emoji} {b.Name}"));
                buildingLegendLabel.Text = buildingLegendText;

                detailsLayout.Add(buildingLegendLabel);
            }

            mainLayout.Add(headerLayout, 0, 0);

            var selectionSummary = new Label
            {
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                TextColor = (Color)Application.Current!.Resources["MapTextPrimary"],
                Text = _viewModel?.SelectedBuilding == null
                    ? "Showing all buildings"
                    : $"Showing {_viewModel.SelectedBuilding.Name} ({_viewModel.SelectedBuilding.LocationCount} locations)",
                InputTransparent = true
            };
            SemanticProperties.SetDescription(selectionSummary, "Current map selection");
            _selectionSummaryLabel = selectionSummary;
            headerLayout.Add(selectionSummary);

            // Map view
            _map = new Microsoft.Maui.Controls.Maps.Map
            {
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill
            };

            // Set initial map region (center on campus - average of all coordinates)
            var centerLocation = new Microsoft.Maui.Devices.Sensors.Location(3.1391, 101.6871); // Center of campus
            _map.MoveToRegion(MapSpan.FromCenterAndRadius(
                centerLocation,
                Distance.FromMiles(0.5)
            ));

            // Pins will be loaded when ViewModel data is ready
            Debug.WriteLine("Map initialized - pins will load when data is available");

            mainLayout.Add(_map, 0, 1);
            RefreshMapPins();

            // Map controls toolbar
            var controlsLayout = new Grid
            {
                Padding = new Thickness(12, 10),
                ColumnSpacing = 8,
                BackgroundColor = (Color)Application.Current!.Resources["MapCard"],
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = GridLength.Star },
                    new ColumnDefinition { Width = new GridLength(56) },
                    new ColumnDefinition { Width = new GridLength(56) },
                    new ColumnDefinition { Width = GridLength.Star }
                }
            };

            Button CreateMapActionButton(string text, string description, bool isPrimary, EventHandler handler)
            {
                var button = new Button
                {
                    Text = text,
                    BackgroundColor = isPrimary ? (Color)Application.Current!.Resources["MapPrimary"] : (Color)Application.Current!.Resources["MapCard"],
                    TextColor = isPrimary ? Colors.White : (Color)Application.Current!.Resources["MapTextPrimary"],
                    BorderColor = isPrimary ? (Color)Application.Current!.Resources["MapPrimary"] : (Color)Application.Current!.Resources["MapBorder"],
                    BorderWidth = 1,
                    CornerRadius = 12,
                    Padding = new Thickness(8, 0),
                    FontSize = 14,
                    FontAttributes = isPrimary ? FontAttributes.Bold : FontAttributes.None,
                    MinimumHeightRequest = 44,
                    MinimumWidthRequest = 44
                };
                SemanticProperties.SetDescription(button, description);
                button.Clicked += handler;
                return button;
            }

            var centerButton = CreateMapActionButton("\uD83C\uDFAF Center", "Centers the map on campus", true, OnCenterMapClicked);
            var zoomInButton = CreateMapActionButton("+", "Zoom in", false, OnZoomInClicked);
            var zoomOutButton = CreateMapActionButton("\u2212", "Zoom out", false, OnZoomOutClicked);
            var floorPlansButton = CreateMapActionButton("\uD83D\uDCD0 Floor Plans", "Opens floor plans", true, OnFloorPlansClicked);

            controlsLayout.Add(centerButton, 0, 0);
            controlsLayout.Add(zoomInButton, 1, 0);
            controlsLayout.Add(zoomOutButton, 2, 0);
            controlsLayout.Add(floorPlansButton, 3, 0);

            mainLayout.Add(controlsLayout, 0, 2);


            // Info label
            _navigationInfoLabel = new Label
            {
                Text = "Tap a pin to view details or start walking navigation",
                FontSize = 12,
                TextColor = (Color)Application.Current!.Resources["MapTextSecondary"],
                Margin = new Thickness(15, 10),
                HorizontalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.WordWrap
            };
            mainLayout.Add(_navigationInfoLabel, 0, 3);

            Content = mainLayout;
                Debug.WriteLine("InitializeMap() completed successfully");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ERROR in InitializeMap: {ex.GetType().Name}");
                Debug.WriteLine($"Message: {ex.Message}");
                Debug.WriteLine($"StackTrace: {ex.StackTrace}");

                // Fall back to a simple layout on error
                try
                {
                    Content = new StackLayout
                    {
                        Padding = 20,
                        Spacing = 10,
                        Children =
                        {
                            new Label { Text = "Map Loading Error", FontSize = 18, FontAttributes = FontAttributes.Bold },
                            new Label { Text = ex.Message, FontSize = 12, TextColor = Colors.Red },
                            new Label { Text = "Please restart the app", FontSize = 12 }
                        }
                    };
                }
                catch { /* Ignore fallback errors */ }
                throw;
            }
        }

        private void AddPinToMap(MapPin mapPin)
        {
            if (_map == null) return;

            // Create more descriptive address for the pin
            var colorEmoji = GetColorEmojiForType(mapPin.Type);
            var pinAddress = $"{colorEmoji} {mapPin.Type.ToUpper()}\n{mapPin.Building}, Floor {mapPin.Floor}";

            var pin = new Pin
            {
                Label = mapPin.Title,
                Address = pinAddress,
                Location = new Microsoft.Maui.Devices.Sensors.Location(mapPin.Coordinates.Latitude, mapPin.Coordinates.Longitude)
            };

            pin.MarkerClicked += (s, e) =>
            {
                Debug.WriteLine($"*** PIN MARKER CLICKED EVENT FIRED *** Pin: {mapPin.Title}");
                OnPinTapped(mapPin);
            };

            _map.Pins.Add(pin);
            Debug.WriteLine($"Added pin to map: {mapPin.Title} ({mapPin.Type}) at {mapPin.Coordinates.Latitude}, {mapPin.Coordinates.Longitude}");
        }

        private void AddClusterPinToMap(ClusterPin cluster)
        {
            if (_map == null || cluster == null) return;

            try
            {
                // Collect buildings in cluster
                var buildingsInCluster = cluster.Pins
                    .Select(p => p.Building)
                    .Distinct()
                    .ToList();

                var buildingInfo = buildingsInCluster.Count == 1 
                    ? buildingsInCluster[0]
                    : $"{buildingsInCluster.Count} buildings";

                var pinAddress = $"{cluster.GetClusterEmoji()} {cluster.GetClusterBadgeText()}\n{cluster.PinCount} {(cluster.PinCount == 1 ? "location" : "locations")} • {cluster.DominantType}\n📍 {buildingInfo}";

                var pin = new Pin
                {
                    Label = cluster.GetClusterBadgeText(),
                    Location = new Microsoft.Maui.Devices.Sensors.Location(
                        cluster.CenterLocation.Latitude,
                        cluster.CenterLocation.Longitude
                    ),
                    Address = pinAddress
                };

                pin.MarkerClicked += (s, e) =>
                {
                    OnClusterTapped(cluster);
                };

                _map.Pins.Add(pin);
                Debug.WriteLine($"Added cluster pin to map: {cluster.GetClusterBadgeText()} ({cluster.DominantType}) at {cluster.CenterLocation.Latitude}, {cluster.CenterLocation.Longitude} with {cluster.PinCount} pins in {buildingInfo}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error adding cluster pin: {ex.Message}");
            }
        }

        private string GetColorEmojiForType(string type)
        {
            return type?.ToLower() switch
            {
                "library" => "🔵",       // Blue
                "cafeteria" => "🟠",    // Orange
                "sports" => "🟢",       // Green
                "lab" => "🟣",          // Purple
                "auditorium" => "🔴",   // Red
                "health" => "🌸",       // Pink/Health
                _ => "⚪"               // Gray
            };
        }

        private CategoryChip CreateFilterButton(string type)
        {
            var chip = new CategoryChip(type, GetFilterColor(type));
            chip.IsSelected = type == _currentFilter;
            chip.Tapped += (s, e) =>
            {
                _currentFilter = type;
                FilterLocations(type);
                UpdateFilterButtonStates();
            };

            _filterChips.Add((type, chip));
            return chip;
        }

        private static Color GetFilterColor(string type) => type switch
        {
            "library" => (Color)Application.Current!.Resources["LibraryColor"],
            "cafeteria" => (Color)Application.Current!.Resources["CafeteriaColor"],
            "sports" => (Color)Application.Current!.Resources["SportsColor"],
            "lab" => (Color)Application.Current!.Resources["LabColor"],
            "auditorium" => (Color)Application.Current!.Resources["AuditoriumColor"],
            "health" => (Color)Application.Current!.Resources["HealthColor"],
            _ => Colors.Gray
        };

        private void UpdateFilterButtonStates()
        {
            foreach (var (type, chip) in _filterChips)
            {
                chip.IsSelected = type == _currentFilter;
            }
        }

        private Button CreateBuildingButton(Building? building)
        {
            var buttonText = building == null ? "All" : $"{building.Emoji} {building.Name} ({building.LocationCount})";
            var isSelected = building == null ? _viewModel?.SelectedBuilding == null : _viewModel?.SelectedBuilding?.Name == building.Name;

            var button = new Button
            {
                Text = buttonText,
                BackgroundColor = isSelected ? (Color)Application.Current!.Resources["MapPrimary"] : (Color)Application.Current!.Resources["MapCard"],
                TextColor = isSelected ? Colors.White : (Color)Application.Current!.Resources["MapTextPrimary"],
                BorderColor = isSelected ? (Color)Application.Current!.Resources["MapPrimary"] : (Color)Application.Current!.Resources["MapBorder"],
                BorderWidth = 1,
                FontSize = 13,
                FontAttributes = isSelected ? FontAttributes.Bold : FontAttributes.None,
                Padding = new Thickness(14, 0),
                CornerRadius = 12,
                MinimumHeightRequest = 44,
                HorizontalOptions = LayoutOptions.Start
            };
            SemanticProperties.SetDescription(button, building == null ? "Show all buildings" : $"Select building {building.Name}");

            button.Clicked += (s, e) =>
            {
                if (_viewModel != null)
                {
                    _viewModel.SelectBuildingCommand.Execute(building);
                    RefreshMapPins();
                    UpdateSelectionSummary();
                    // Update all building buttons appearance
                    Debug.WriteLine($"Selected building: {(building == null ? "All Buildings" : building.Name)}");
                }
            };

            return button;
        }

        private void UpdateSelectionSummary()
        {
            if (_selectionSummaryLabel == null)
            {
                return;
            }

            var building = _viewModel?.SelectedBuilding;
            _selectionSummaryLabel.Text = building == null
                ? "Showing all buildings"
                : $"Showing {building.Name} ({building.LocationCount} locations)";
        }

        private void FilterLocations(string type)
        {
            if (_viewModel?.MapPins == null) return;

            foreach (var pin in _viewModel.MapPins)
            {
                // Check type filter
                var typeMatch = type == "All" || pin.Type.Equals(type, StringComparison.OrdinalIgnoreCase);

                // Check building filter
                var buildingMatch = _viewModel.SelectedBuilding == null || 
                                   pin.Building.Equals(_viewModel.SelectedBuilding.Name, StringComparison.OrdinalIgnoreCase);

                // Pin is visible if it matches both filters
                pin.IsVisible = typeMatch && buildingMatch;
            }

            RefreshMapPins();
        }

        private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
        {
            if (_viewModel?.MapPins == null) return;

            var searchText = e.NewTextValue?.ToLower() ?? string.Empty;

            foreach (var pin in _viewModel.MapPins)
            {
                // Check search match
                var searchMatch = string.IsNullOrEmpty(searchText) ||
                    pin.Title.ToLower().Contains(searchText) ||
                    pin.Type.ToLower().Contains(searchText) ||
                    pin.Building.ToLower().Contains(searchText) ||
                    pin.Subtitle.ToLower().Contains(searchText);

                // Check building filter
                var buildingMatch = _viewModel.SelectedBuilding == null || 
                                   pin.Building.Equals(_viewModel.SelectedBuilding.Name, StringComparison.OrdinalIgnoreCase);

                // Pin is visible if it matches both search and building filter
                pin.IsVisible = searchMatch && buildingMatch;
            }

            RefreshMapPins();
        }

        private void RefreshMapPins()
        {
            if (_map == null) return;

            _map.Pins.Clear();

            // Add cluster pins if available and have items
            if (_viewModel?.ClusterPins != null && _viewModel.ClusterPins.Count > 0)
            {
                Debug.WriteLine($"RefreshMapPins: Using ClusterPins ({_viewModel.ClusterPins.Count} total)");
                foreach (var cluster in _viewModel.ClusterPins)
                {
                    if (cluster.IsCluster && !cluster.IsExpanded)
                    {
                        // Display as cluster pin
                        AddClusterPinToMap(cluster);
                    }
                    else if (cluster.Pins.Count == 1)
                    {
                        // Single pin in cluster, display normally
                        AddPinToMap(cluster.Pins[0]);
                    }
                    else if (cluster.IsExpanded)
                    {
                        // Cluster is expanded, show individual pins
                        foreach (var pin in cluster.Pins)
                        {
                            if (pin.IsVisible)
                            {
                                AddPinToMap(pin);
                            }
                        }
                    }
                }
            }
            // Fallback: if no clusters, display regular pins
            else if (_viewModel?.MapPins != null && _viewModel.MapPins.Count > 0)
            {
                Debug.WriteLine($"RefreshMapPins: Using MapPins fallback ({_viewModel.MapPins.Count} total)");
                foreach (var pin in _viewModel.MapPins)
                {
                    if (pin.IsVisible)
                    {
                        AddPinToMap(pin);
                    }
                }
            }
            else
            {
                Debug.WriteLine("RefreshMapPins: No pins or clusters available");
            }

            AddOrRefreshCurrentLocationPin();
            Debug.WriteLine($"Map refreshed with {_map.Pins.Count} visible pins/clusters");
        }

        private async void OnPinTapped(MapPin mapPin)
        {
            Debug.WriteLine($"*** OnPinTapped CALLED *** Pin tapped: {mapPin.Title} (ID: {mapPin.LocationId})");

            var action = await DisplayActionSheetAsync(
                mapPin.Title,
                "Cancel",
                null,
                "Navigate Here",
                "View Details");

            if (action == "Navigate Here")
            {
                var destination = _viewModel?.Locations.FirstOrDefault(l => l.Id == mapPin.LocationId);
                if (destination != null)
                    await StartNavigationAsync(destination);
                return;
            }

            if (action == "View Details")
                NavigateToLocation(mapPin.LocationId);
        }

        private void OnClusterTapped(ClusterPin cluster)
        {
            if (cluster == null) return;

            Debug.WriteLine($"*** CLUSTER TAPPED EVENT FIRED *** Cluster tapped: {cluster.PinCount} pins, type: {cluster.DominantType}");

            if (!cluster.IsCluster)
            {
                // Single pin, navigate to it
                if (cluster.Pins.Count == 1)
                {
                    OnPinTapped(cluster.Pins[0]);
                }
                return;
            }

            // Expand cluster with animation
            if (!cluster.IsExpanded)
            {
                AnimateClusterExpansion(cluster);
            }
            else
            {
                // Collapse cluster with animation
                AnimateClusterCollapse(cluster);
            }
        }

        private async void AnimateClusterExpansion(ClusterPin cluster)
        {
            if (_map == null) return;

            try
            {
                // Disable map interactions briefly
                _map.IsEnabled = false;

                // Animate zoom with slight fade
                // Start zoom animation
                var zoomTask = MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    ZoomToCluster(cluster);
                    await Task.Delay(100);
                });

                await zoomTask;

                // Update view model
                _viewModel?.ExpandCluster(cluster);
                cluster.IsExpanded = true;

                // Slight delay before refresh for smooth animation
                await Task.Delay(300);

                // Refresh pins
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    RefreshMapPins();
                });

                Debug.WriteLine($"Cluster expanded with animation, zoomed to show {cluster.PinCount} pins");

                // Re-enable map after animation
                await Task.Delay(200);
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    _map.IsEnabled = true;
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error animating cluster expansion: {ex.Message}");
                _map.IsEnabled = true;
            }
        }

        private async void AnimateClusterCollapse(ClusterPin cluster)
        {
            if (_map == null) return;

            try
            {
                // Disable map interactions briefly
                _map.IsEnabled = false;

                // Collapse with animation
                _viewModel?.CollapseCluster(cluster);
                cluster.IsExpanded = false;

                // Fade out current pins
                await Task.Delay(150);

                // Refresh pins with collapse
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    RefreshMapPins();
                });

                // Brief zoom out effect
                await Task.Delay(200);

                Debug.WriteLine($"Cluster collapsed with animation");

                // Re-enable map
                _map.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error animating cluster collapse: {ex.Message}");
                _map.IsEnabled = true;
            }
        }

        private void ZoomToCluster(ClusterPin cluster)
        {
            if (_map == null || cluster == null) return;

            try
            {
                // Calculate zoom level based on cluster radius
                // Smaller cluster = more zoom
                var radiusInMiles = cluster.ClusterRadius * 0.621371; // Convert km to miles
                var zoomDistance = Math.Max(radiusInMiles * 3, 0.25); // At least 0.25 miles

                _map.MoveToRegion(MapSpan.FromCenterAndRadius(
                    new Microsoft.Maui.Devices.Sensors.Location(
                        cluster.CenterLocation.Latitude,
                        cluster.CenterLocation.Longitude
                    ),
                    Distance.FromMiles(zoomDistance)
                ));

                Debug.WriteLine($"Zoomed to cluster at {cluster.CenterLocation.Latitude}, {cluster.CenterLocation.Longitude}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error zooming to cluster: {ex.Message}");
            }
        }

        private async void NavigateToLocation(string locationId)
        {
            try
            {
                var navUrl = $"location-details?id={Uri.EscapeDataString(locationId)}";
                Debug.WriteLine($"Navigating to: {navUrl}");
                await Shell.Current.GoToAsync(navUrl);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Navigation error: {ex.Message}");
                await DisplayAlertAsync("Navigation Error", $"Could not navigate to location details: {ex.Message}", "OK");
            }
        }

        private async void OnCenterMapClicked(object? sender, EventArgs e)
        {
            if (_map == null) return;

            try
            {
                var location = await GetCurrentGpsLocationAsync();
                if (location == null)
                    return;

                _currentGpsLocation = location;
                AddOrRefreshCurrentLocationPin();

                _map.MoveToRegion(MapSpan.FromCenterAndRadius(
                    location,
                    Distance.FromMeters(250)));

                if (_navigationInfoLabel != null && _navigationDestination == null)
                    _navigationInfoLabel.Text = $"Current GPS: {location.Latitude:F6}, {location.Longitude:F6}";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Current location error: {ex.Message}");
                await DisplayAlertAsync("Location Error", ex.Message, "OK");
            }
        }

        private void OnZoomInClicked(object? sender, EventArgs e)
        {
            if (_map?.VisibleRegion == null) return;

            try
            {
                var region = _map.VisibleRegion;
                var newRegion = MapSpan.FromCenterAndRadius(
                    region.Center,
                    Distance.FromMiles(region.Radius.Miles / 2)
                );
                _map.MoveToRegion(newRegion);
                Debug.WriteLine("Zoomed in");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Zoom in error: {ex.Message}");
            }
        }

        private void OnZoomOutClicked(object? sender, EventArgs e)
        {
            if (_map?.VisibleRegion == null) return;

            try
            {
                var region = _map.VisibleRegion;
                var newRegion = MapSpan.FromCenterAndRadius(
                    region.Center,
                    Distance.FromMiles(region.Radius.Miles * 2)
                );
                _map.MoveToRegion(newRegion);
                Debug.WriteLine("Zoomed out");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Zoom out error: {ex.Message}");
            }
        }

        private async void OnFloorPlansClicked(object? sender, EventArgs e)
        {
            try
            {
                if (_viewModel?.SelectedBuilding == null)
                {
                    await DisplayAlertAsync("No Building Selected", "Please select a building first to view its floor plans", "OK");
                    return;
                }

                Debug.WriteLine($"Navigating to floor plan for building: {_viewModel.SelectedBuilding.Name}");

                // Get the FloorPlanPage and load data
                var floorPlanPage = ServiceHelper.GetService<FloorPlanPage>();
                if (floorPlanPage != null && _viewModel?.Locations != null)
                {
                    // Convert ObservableCollection to List and load the floor plans
                    var locationsList = _viewModel.Locations.ToList();
                    floorPlanPage.LoadBuildingFloorPlans(_viewModel.SelectedBuilding, locationsList);
                }

                // Use absolute routing with proper URI format
                await Shell.Current.GoToAsync("///floorplan");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Floor plans navigation error: {ex.Message}");
                await DisplayAlertAsync("Navigation Error", $"Could not open floor plans: {ex.Message}", "OK");
            }
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            Debug.WriteLine($"*** CampusMapPage APPEARED *** Map pins count: {_map?.Pins.Count ?? 0}, ViewModel has {_viewModel?.MapPins?.Count ?? 0} pins");

            if (_viewModel != null)
            {
                // Load locations from ViewModel (async operation)
                // The LoadLocationsCommand will populate MapPins, which triggers PropertyChanged -> RefreshMapPins
                await _viewModel.LoadLocationsCommand.ExecuteAsync(null);
                RefreshMapPins();
                FocusOnPendingLocation();
            }
        }

        private void FocusOnPendingLocation()
        {
            if (string.IsNullOrEmpty(_focusLocationId) || _map == null || _viewModel == null)
                return;

            var focusId = _focusLocationId;
            var location = _viewModel.Locations.FirstOrDefault(l => l.Id == focusId);
            _focusLocationId = null;

            if (location?.Coordinates == null)
                return;

            if (location.Coordinates.Latitude == 0 && location.Coordinates.Longitude == 0)
            {
                Debug.WriteLine($"Location '{location.Name}' has no valid coordinates; map not moved.");
                return;
            }

            var cluster = _viewModel.ClusterPins.FirstOrDefault(c => c.IsCluster && c.Pins.Any(p => p.LocationId == focusId));
            if (cluster != null && !cluster.IsExpanded)
            {
                _viewModel.ExpandCluster(cluster);
                RefreshMapPins();
            }

            _map.MoveToRegion(MapSpan.FromCenterAndRadius(
                new Microsoft.Maui.Devices.Sensors.Location(location.Coordinates.Latitude, location.Coordinates.Longitude),
                Distance.FromMeters(150)));
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            Debug.WriteLine("*** CampusMapPage DISAPPEARED ***");

            StopNavigation();

            if (_viewModel != null)
            {
                _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
            }
        }

        private async Task<Microsoft.Maui.Devices.Sensors.Location?> GetCurrentGpsLocationAsync()
        {
            var permission = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (permission != PermissionStatus.Granted)
                permission = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();

            if (permission != PermissionStatus.Granted)
            {
                await DisplayAlertAsync(
                    "Location Permission Required",
                    "CampusGuide needs your location to provide real-time walking navigation.",
                    "OK");
                return null;
            }

            var request = new GeolocationRequest(
                GeolocationAccuracy.Best,
                TimeSpan.FromSeconds(10));

            return await Geolocation.Default.GetLocationAsync(request);
        }

        private async Task StartNavigationAsync(LocationModel destination)
        {
            if (_map == null || _routingService == null)
            {
                await DisplayAlertAsync("Navigation Unavailable", "Routing service is not available.", "OK");
                return;
            }

            if (destination.Coordinates == null ||
                (destination.Coordinates.Latitude == 0 && destination.Coordinates.Longitude == 0))
            {
                await DisplayAlertAsync("Invalid Destination", "This location does not have valid map coordinates.", "OK");
                return;
            }

            StopNavigation();

            var current = await GetCurrentGpsLocationAsync();
            if (current == null)
                return;

            _navigationDestination = destination;
            _currentGpsLocation = current;
            _currentStepIndex = 0;

            try
            {
                await CalculateAndDisplayRouteAsync(current, destination);

                _navigationCts = new CancellationTokenSource();
                _ = MonitorNavigationAsync(_navigationCts.Token);
            }
            catch (Exception ex)
            {
                StopNavigation();
                Debug.WriteLine($"Navigation start error: {ex}");
                await DisplayAlertAsync(
                    "Route Error",
                    $"Could not calculate a walking route. {ex.Message}",
                    "OK");
            }
        }

        private async Task CalculateAndDisplayRouteAsync(
            Microsoft.Maui.Devices.Sensors.Location origin,
            LocationModel destination)
        {
            if (_routingService == null || _map == null)
                return;

            var route = await _routingService.GetWalkingRouteAsync(
                new Coordinates
                {
                    Latitude = origin.Latitude,
                    Longitude = origin.Longitude
                },
                destination.Coordinates);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                DrawRoute(route);
                AddOrRefreshCurrentLocationPin();

                if (route.PolylinePoints.Count > 0)
                    ZoomToRoute(route.PolylinePoints);

                UpdateNavigationInstruction(route);
            });
        }

        private void DrawRoute(NavigationRoute route)
        {
            if (_map == null)
                return;

            if (_activeRoutePolyline != null)
                _map.MapElements.Remove(_activeRoutePolyline);

            var polyline = new Microsoft.Maui.Controls.Maps.Polyline
            {
                StrokeColor = (Color)Application.Current!.Resources["MapPrimary"],
                StrokeWidth = 8
            };

            foreach (var point in route.PolylinePoints)
            {
                polyline.Geopath.Add(
                    new Microsoft.Maui.Devices.Sensors.Location(
                        point.Latitude,
                        point.Longitude));
            }

            _activeRoutePolyline = polyline;
            _map.MapElements.Add(polyline);
        }

        private void UpdateNavigationInstruction(NavigationRoute route)
        {
            if (_navigationInfoLabel == null || _navigationDestination == null)
                return;

            var etaMinutes = Math.Max(1, (int)Math.Ceiling(route.Duration.TotalMinutes));
            var distanceText = route.DistanceMeters >= 1000
                ? $"{route.DistanceMeters / 1000.0:0.0} km"
                : $"{route.DistanceMeters} m";

            if (route.Steps.Count == 0)
            {
                _navigationInfoLabel.Text =
                    $"Walking to {_navigationDestination.Name} • {distanceText} • about {etaMinutes} min";
                return;
            }

            _currentStepIndex = Math.Clamp(_currentStepIndex, 0, route.Steps.Count - 1);
            var step = route.Steps[_currentStepIndex];

            _navigationInfoLabel.Text =
                $"Walking to {_navigationDestination.Name} • {distanceText} • about {etaMinutes} min\n" +
                $"Next: {step.Instruction} ({step.DistanceText})";
        }

        private async Task MonitorNavigationAsync(CancellationToken cancellationToken)
        {
            if (_navigationDestination == null)
                return;

            var lastRouteOrigin = _currentGpsLocation;

            try
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(8));

                while (await timer.WaitForNextTickAsync(cancellationToken))
                {
                    var current = await GetCurrentGpsLocationAsync();
                    if (current == null || _navigationDestination == null)
                        continue;

                    _currentGpsLocation = current;

                    MainThread.BeginInvokeOnMainThread(AddOrRefreshCurrentLocationPin);

                    var remaining = Microsoft.Maui.Devices.Sensors.Location.CalculateDistance(
                        current,
                        new Microsoft.Maui.Devices.Sensors.Location(
                            _navigationDestination.Coordinates.Latitude,
                            _navigationDestination.Coordinates.Longitude),
                        DistanceUnits.Kilometers) * 1000;

                    if (remaining <= 20)
                    {
                        MainThread.BeginInvokeOnMainThread(async () =>
                        {
                            StopNavigation();
                            if (_navigationInfoLabel != null)
                                _navigationInfoLabel.Text = $"You have arrived at {_navigationDestination?.Name}.";
                            await DisplayAlertAsync("Arrived", $"You have arrived at {_navigationDestination?.Name}.", "OK");
                        });
                        return;
                    }

                    if (lastRouteOrigin == null)
                    {
                        lastRouteOrigin = current;
                        continue;
                    }

                    var movedMeters = Microsoft.Maui.Devices.Sensors.Location.CalculateDistance(
                        lastRouteOrigin,
                        current,
                        DistanceUnits.Kilometers) * 1000;

                    // Recalculate after meaningful movement to keep directions current
                    // without calling the routing API on every GPS sample.
                    if (movedMeters >= 25)
                    {
                        await CalculateAndDisplayRouteAsync(current, _navigationDestination);
                        lastRouteOrigin = current;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Expected when navigation stops or page closes.
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Navigation monitoring error: {ex}");
            }
        }

        private void AddOrRefreshCurrentLocationPin()
        {
            if (_map == null || _currentGpsLocation == null)
                return;

            var existing = _map.Pins.FirstOrDefault(p => p.Label == "You are here");
            if (existing != null)
                _map.Pins.Remove(existing);

            _map.Pins.Add(new Pin
            {
                Label = "You are here",
                Address = "Live GPS location",
                Location = _currentGpsLocation
            });
        }

        private void ZoomToRoute(List<Coordinates> points)
        {
            if (_map == null || points.Count == 0)
                return;

            var minLat = points.Min(p => p.Latitude);
            var maxLat = points.Max(p => p.Latitude);
            var minLng = points.Min(p => p.Longitude);
            var maxLng = points.Max(p => p.Longitude);

            var center = new Microsoft.Maui.Devices.Sensors.Location(
                (minLat + maxLat) / 2,
                (minLng + maxLng) / 2);

            var northWest = new Microsoft.Maui.Devices.Sensors.Location(maxLat, minLng);
            var southEast = new Microsoft.Maui.Devices.Sensors.Location(minLat, maxLng);
            var diagonalKm = Microsoft.Maui.Devices.Sensors.Location.CalculateDistance(
                northWest,
                southEast,
                DistanceUnits.Kilometers);

            _map.MoveToRegion(MapSpan.FromCenterAndRadius(
                center,
                Distance.FromKilometers(Math.Max(0.15, diagonalKm * 0.65))));
        }

        private void StopNavigation()
        {
            _navigationCts?.Cancel();
            _navigationCts?.Dispose();
            _navigationCts = null;
            _navigationDestination = null;
            _currentStepIndex = 0;

            if (_map != null && _activeRoutePolyline != null)
                _map.MapElements.Remove(_activeRoutePolyline);

            _activeRoutePolyline = null;
        }
    }
}
