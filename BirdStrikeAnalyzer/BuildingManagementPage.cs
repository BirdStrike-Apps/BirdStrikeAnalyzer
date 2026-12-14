using BirdStrikeAnalyzer.Model;
using System.Globalization;
using Microsoft.Maui.Controls.Shapes;

namespace BirdStrikeAnalyzer;

public class BuildingManagementPage : ContentPage
{
    private readonly BusinessLogic _businessLogic;

    private bool _isBusy;

    private readonly Picker _buildingPicker = new()
    {
        Title = "Select a building"
    };

    private readonly Picker _doorPicker = new()
    {
        Title = "Select a door",
        ItemDisplayBinding = new Binding(nameof(BuildingDoors.Door))
    };

    private static readonly Color Accent = Color.FromArgb("#88B5DC");
    private static readonly Color Ink = Color.FromArgb("#1E293B");
    private static readonly Color Muted = Color.FromArgb("#64748B");
    private static readonly Color Danger = Color.FromArgb("#DC2626");

    private readonly Label _latitudeLabel = ValueLabel("—");
    private readonly Label _longitudeLabel = ValueLabel("—");
    private readonly Label _selectedBuildingLabel = ValueLabel("None");
    private readonly Label _doorCountLabel = ValueLabel("0");
    private readonly Label _buildingHint = new() { FontSize = 12, TextColor = Muted };
    private readonly ActivityIndicator _loading = new() { Color = Ink, HeightRequest = 22 };

    private readonly Button _addBuildingButton =
    CreateStyledButton("+ Add Building", primary: true);

    private readonly Button _editBuildingButton =
        CreateStyledButton("✎ Edit");

    private readonly Button _deleteBuildingButton =
        CreateStyledButton("🗑 Delete", danger: true);

    private readonly Button _addDoorButton =
        CreateStyledButton("+ Add Door", primary: true);

    private readonly Button _editDoorButton =
        CreateStyledButton("✎ Edit");

    private readonly Button _deleteDoorButton =
        CreateStyledButton("🗑 Delete", danger: true);

    private string? SelectedBuilding =>
        _buildingPicker.SelectedItem as string;

    private BuildingDoors? SelectedDoor =>
        _doorPicker.SelectedItem as BuildingDoors;

    public BuildingManagementPage(BusinessLogic businessLogic)
    {
        _businessLogic = businessLogic;

        Title = "Manage Buildings";

        // Building selection event.
        _buildingPicker.SelectedIndexChanged += async (sender, e) =>
        {
            if (!_isBusy)
                await ExecuteAsync(() => LoadDoorsAsync());
        };

        // Door selection event.
        _doorPicker.SelectedIndexChanged += (sender, e) =>
        {
            UpdateDoorDetails();
            UpdateButtons();
        };

        // Building button events.
        _addBuildingButton.Clicked += async (sender, e) =>
            await ExecuteAsync(AddBuildingAsync);

        _editBuildingButton.Clicked += async (sender, e) =>
            await ExecuteAsync(EditBuildingAsync);

        _deleteBuildingButton.Clicked += async (sender, e) =>
            await ExecuteAsync(DeleteBuildingAsync);

        // Door button events.
        _addDoorButton.Clicked += async (sender, e) =>
            await ExecuteAsync(AddDoorAsync);

        _editDoorButton.Clicked += async (sender, e) =>
            await ExecuteAsync(EditDoorAsync);

        _deleteDoorButton.Clicked += async (sender, e) =>
            await ExecuteAsync(DeleteDoorAsync);

        // Page-specific styling; the rest of the app is unchanged.
        Background = new SolidColorBrush(Color.FromArgb("#F1F5F9"));
        StylePicker(_buildingPicker);
        StylePicker(_doorPicker);

        var summary = TwoColumns(
            CreateCard(new VerticalStackLayout
            {
                Spacing = 6,
                Children = { Caption("Selected building"), _selectedBuildingLabel }
            }),
            CreateCard(new VerticalStackLayout
            {
                Spacing = 6,
                Children = { Caption("Associated doors"), _doorCountLabel }
            }));

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                MaximumWidthRequest = 860,
                HorizontalOptions = LayoutOptions.Center,
                Padding = new Thickness(20),
                Spacing = 16,
                Children =
                {
                    Heading("Manage Buildings", 28),
                    Caption("Manage campus buildings and their entrances."),
                    summary,
                    CreateCard(new VerticalStackLayout
                    {
                        Spacing = 12,
                        Children =
                        {
                            SectionHeader("Buildings", _addBuildingButton),
                            UiStyle.Divider(),
                            FieldLabel("Building"),
                            _buildingPicker,
                            _buildingHint,
                            ActionRow(_editBuildingButton, _deleteBuildingButton)
                        }
                    }),
                    CreateCard(new VerticalStackLayout
                    {
                        Spacing = 12,
                        Children =
                        {
                            SectionHeader("Doors", _addDoorButton),
                            UiStyle.Divider(),
                            FieldLabel("Door"),
                            _doorPicker,
                            ActionRow(_editDoorButton, _deleteDoorButton),
                            new Border
                            {
                                BackgroundColor = Color.FromArgb("#F1F5F9"),
                                StrokeThickness = 0,
                                StrokeShape = new RoundRectangle { CornerRadius = 10 },
                                Padding = new Thickness(14),
                                Content = new VerticalStackLayout
                                {
                                    Spacing = 12,
                                    Children =
                                    {
                                        Heading("Door coordinates", 15),
                                        TwoColumns(
                                            new VerticalStackLayout { Spacing = 4, Children = { Caption("Latitude"), _latitudeLabel } },
                                            new VerticalStackLayout { Spacing = 4, Children = { Caption("Longitude"), _longitudeLabel } })
                                    }
                                }
                            }
                        }
                    }),
                    _loading,
                    new Label { Text = "BirdStrike Analyzer · Management", FontSize = 12, TextColor = Muted, HorizontalTextAlignment = TextAlignment.Center }
                }
            }
        };

        SizeChanged += (_, _) =>
        {
            if (Width > 0 && Content is ScrollView scroll && scroll.Content is VerticalStackLayout layout)
                layout.WidthRequest = Math.Min(Width, 860);
        };

        UpdateButtons();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await ExecuteAsync(
            () => LoadBuildingsAsync(SelectedBuilding));
    }

    private static Label Heading(string text, double size) => new()
    {
        Text = text,
        FontSize = size,
        FontAttributes = FontAttributes.Bold,
        TextColor = Ink
    };

    private static Label Caption(string text) => new()
    {
        Text = text,
        FontSize = 13,
        TextColor = Muted
    };

    private static Label FieldLabel(string text) => Heading(text, 14);
    private static Label ValueLabel(string text) => Heading(text, 17);

    private static Border CreateCard(View content) => new()
    {
        BackgroundColor = Colors.White,
        Stroke = new SolidColorBrush(Color.FromArgb("#E2E8F0")),
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = 14 },
        Padding = new Thickness(16),
        Content = content
    };

    private static void StylePicker(Picker picker)
    {
        picker.FontSize = 15;
        picker.TextColor = Ink;
        picker.TitleColor = Muted;
        picker.BackgroundColor = Colors.White;
        picker.MinimumHeightRequest = 44;
    }

    private static Button CreateStyledButton(
    string text,
    bool primary = false,
    bool danger = false) => new()
    {
        Text = text,
        FontSize = 13,
        FontAttributes = FontAttributes.Bold,
        CornerRadius = 8,
        MinimumHeightRequest = 40,
        Padding = new Thickness(12, 6),

        BackgroundColor = danger
        ? Color.FromArgb("#FEE2E2")   // Light red
        : primary
            ? Color.FromArgb("#DCFCE7") // Light green
            : Color.FromArgb("#DBEAFE"), // Light blue

        TextColor = danger
        ? Color.FromArgb("#B91C1C")   // Dark red
        : primary
            ? Color.FromArgb("#166534") // Dark green
            : Color.FromArgb("#1D4ED8"), // Dark blue

        BorderWidth = 0
    };

    private static Grid TwoColumns(View left, View right)
    {
        var grid = new Grid
        {
            ColumnSpacing = 12,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Star },
                new ColumnDefinition { Width = GridLength.Star }
            }
        };
        grid.Add(left, 0, 0);
        grid.Add(right, 1, 0);
        return grid;
    }

    private static Grid SectionHeader(string title, Button addButton)
    {
        var grid = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Star },
                new ColumnDefinition { Width = GridLength.Auto }
            }
        };
        var heading = Heading(title, 20);
        heading.VerticalOptions = LayoutOptions.Center;
        grid.Add(heading, 0, 0);
        grid.Add(addButton, 1, 0);
        return grid;
    }

    private static HorizontalStackLayout ActionRow(Button edit, Button delete) => new()
    {
        HorizontalOptions = LayoutOptions.End,
        Spacing = 8,
        Children = { edit, delete }
    };

    // Retrieve all buildings.
    private async Task LoadBuildingsAsync(
        string? selectedBuilding = null)
    {
        var buildings = await _businessLogic.GetBuildingsAsync();

        _buildingPicker.ItemsSource = buildings.ToList();

        _buildingPicker.SelectedItem = selectedBuilding;

        await LoadDoorsAsync();
    }

    // Retrieve doors belonging to the selected building.
    private async Task LoadDoorsAsync(
        Guid? selectedDoorId = null)
    {
        _doorPicker.SelectedIndex = -1;
        _doorPicker.ItemsSource = null;

        if (SelectedBuilding is not null)
        {
            var doors = await _businessLogic.GetDoorsAsync(
                SelectedBuilding);

            _doorPicker.ItemsSource = doors.ToList();

            if (selectedDoorId.HasValue)
            {
                _doorPicker.SelectedItem = doors.FirstOrDefault(
                    door => door.BuildingDoorId == selectedDoorId);
            }
        }

        UpdateDoorDetails();
        UpdateButtons();
    }

    // Display the selected door's coordinates.
    private void UpdateDoorDetails()
    {
        _latitudeLabel.Text = SelectedDoor?.Latitude.ToString("F6", CultureInfo.InvariantCulture) ?? "—";
        _longitudeLabel.Text = SelectedDoor?.Longitude.ToString("F6", CultureInfo.InvariantCulture) ?? "—";
    }

    // Enable or disable buttons based on selection.
    private void UpdateButtons()
    {
        bool hasBuilding = SelectedBuilding is not null;
        bool hasDoor = SelectedDoor is not null;

        _buildingPicker.IsEnabled = !_isBusy;
        _doorPicker.IsEnabled = !_isBusy && hasBuilding;

        _addBuildingButton.IsEnabled = !_isBusy;

        _editBuildingButton.IsEnabled =
            !_isBusy && hasBuilding;

        _deleteBuildingButton.IsEnabled =
            !_isBusy && hasBuilding;

        _addDoorButton.IsEnabled =
            !_isBusy && hasBuilding;

        _editDoorButton.IsEnabled =
            !_isBusy && hasDoor;

        _deleteDoorButton.IsEnabled =
            !_isBusy && hasDoor;

        _selectedBuildingLabel.Text = SelectedBuilding ?? "None selected";
        _doorCountLabel.Text = (_doorPicker.ItemsSource?.Count ?? 0).ToString();
        _buildingHint.Text = hasBuilding ? "Manage selected building" : "Select a building to continue";
        _loading.IsRunning = _isBusy;
        _loading.IsVisible = _isBusy;

        foreach (var button in new[] { _addBuildingButton, _editBuildingButton,
            _deleteBuildingButton, _addDoorButton, _editDoorButton, _deleteDoorButton })
        {
            button.Opacity = button.IsEnabled ? 1 : 0.4;
        }

    }

    // Execute operations and handle errors in one place.
    private async Task ExecuteAsync(Func<Task> operation)
    {
        if (_isBusy)
            return;

        _isBusy = true;
        UpdateButtons();

        try
        {
            await operation();
        }
        catch (ArgumentException ex)
        {
            await DisplayAlertAsync(
                "Invalid Input", ex.Message, "OK");
        }
        catch (InvalidOperationException ex)
        {
            await DisplayAlertAsync(
                "Error", ex.Message, "OK");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);

            await DisplayAlertAsync(
                "Error",
                "Unable to complete the operation.",
                "OK");
        }
        finally
        {
            _isBusy = false;
            UpdateButtons();
        }
    }

    // Reusable popup prompts for door information.
    private async Task<(string Door, double Latitude,
        double Longitude)?> GetDoorInputAsync(
        string title,
        BuildingDoors? existingDoor = null,
        string defaultDoor = "")
    {
        var door = await DisplayPromptAsync(
            title,
            "Enter door number or name:",
            initialValue: existingDoor?.Door ?? defaultDoor);

        if (door is null)
            return null;

        var latitudeInput = await DisplayPromptAsync(
            title,
            "Enter latitude:",
            initialValue: existingDoor?.Latitude.ToString(
                CultureInfo.InvariantCulture) ?? "",
            keyboard: Keyboard.Numeric);

        if (latitudeInput is null)
            return null;

        var longitudeInput = await DisplayPromptAsync(
            title,
            "Enter longitude:",
            initialValue: existingDoor?.Longitude.ToString(
                CultureInfo.InvariantCulture) ?? "",
            keyboard: Keyboard.Numeric);

        if (longitudeInput is null)
            return null;

        if (!double.TryParse(
                latitudeInput,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double latitude) ||

            !double.TryParse(
                longitudeInput,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double longitude))
        {
            throw new ArgumentException(
                "Please enter valid coordinates.");
        }

        return (door.Trim(), latitude, longitude);
    }

    // 1. Add Building.
    private async Task AddBuildingAsync()
    {
        var buildingName = await DisplayPromptAsync(
            "Add Building",
            "Enter building name:");

        if (buildingName is null)
            return;

        if (string.IsNullOrWhiteSpace(buildingName))
            throw new ArgumentException(
                "Building name is required.");

        var input = await GetDoorInputAsync(
            "Add First Door",
            defaultDoor: "1");

        if (input is null)
            return;

        await _businessLogic.AddBuildingAsync(
            buildingName,
            input.Value.Door,
            input.Value.Latitude,
            input.Value.Longitude);

        await LoadBuildingsAsync(buildingName.Trim());

        await DisplayAlertAsync(
            "Success",
            "Building added successfully.",
            "OK");
    }

    // 2. Edit Building.
    private async Task EditBuildingAsync()
    {
        var building = SelectedBuilding;

        if (building is null)
            return;

        var newName = await DisplayPromptAsync(
            "Edit Building",
            "Enter the new building name:",
            initialValue: building);

        if (newName is null)
            return;

        await _businessLogic.EditBuildingAsync(
            building,
            newName);

        await LoadBuildingsAsync(newName.Trim());

        await DisplayAlertAsync(
            "Success",
            "Building updated successfully.",
            "OK");
    }

    // 3. Delete Building.
    private async Task DeleteBuildingAsync()
    {
        var building = SelectedBuilding;

        if (building is null)
            return;

        bool confirmed = await DisplayAlertAsync(
            "Delete Building",
            $"Are you sure you want to delete '{building}' " +
            "and all its associated doors?",
            "Delete",
            "Cancel");

        if (!confirmed)
            return;

        await _businessLogic.DeleteBuildingAsync(building);

        await LoadBuildingsAsync();

        await DisplayAlertAsync(
            "Success",
            "Building deleted successfully.",
            "OK");
    }

    // 4. Add Door.
    private async Task AddDoorAsync()
    {
        var building = SelectedBuilding;

        if (building is null)
            return;

        var input = await GetDoorInputAsync("Add Door");

        if (input is null)
            return;

        await _businessLogic.AddDoorAsync(
            building,
            input.Value.Door,
            input.Value.Latitude,
            input.Value.Longitude);

        await LoadDoorsAsync();

        await DisplayAlertAsync(
            "Success",
            "Door added successfully.",
            "OK");
    }

    // 5. Edit Door.
    private async Task EditDoorAsync()
    {
        var door = SelectedDoor;

        if (door is null)
            return;

        var input = await GetDoorInputAsync(
            "Edit Door", door);

        if (input is null)
            return;

        await _businessLogic.EditDoorAsync(
            door.BuildingDoorId,
            input.Value.Door,
            input.Value.Latitude,
            input.Value.Longitude);

        await LoadDoorsAsync(door.BuildingDoorId);

        await DisplayAlertAsync(
            "Success",
            "Door updated successfully.",
            "OK");
    }

    // 6. Delete Door.
    private async Task DeleteDoorAsync()
    {
        var door = SelectedDoor;

        if (door is null)
            return;

        bool confirmed = await DisplayAlertAsync(
            "Delete Door",
            $"Are you sure you want to delete door '{door.Door}'?",
            "Delete",
            "Cancel");

        if (!confirmed)
            return;

        await _businessLogic.DeleteDoorAsync(
            door.BuildingDoorId);

        await LoadDoorsAsync();

        await DisplayAlertAsync(
            "Success",
            "Door deleted successfully.",
            "OK");
    }
}
