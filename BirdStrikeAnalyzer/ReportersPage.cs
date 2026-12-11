using BirdStrikeAnalyzer.Model;
using Microsoft.Maui.Layouts;

namespace BirdStrikeAnalyzer;

/// <summary>Reporter directory and building assignments. Data operations stay in the model layers.</summary>
public sealed class ReportersPage : ContentPage
{
    private static readonly Color Ink = Color.FromArgb("#101820");
    private static readonly Color Muted = Color.FromArgb("#64748B");
    private static readonly Color Accent = Color.FromArgb("#85B5DF");

    private readonly BusinessLogic _businessLogic;
    private readonly VerticalStackLayout _rows = new() { Spacing = 0 };
    private readonly SearchBar _search = new() { Placeholder = "Search users by name or ID" };
    private IReadOnlyList<ReporterBuildingAssignment> _loadedReporters = Array.Empty<ReporterBuildingAssignment>();
    private IReadOnlyList<string> _loadedBuildings = Array.Empty<string>();
    private readonly Label _status = new() { TextColor = Muted, FontSize = 13 };
    private readonly Entry _firstName = new() { Placeholder = "First name", ReturnType = ReturnType.Next };
    private readonly Entry _lastName = new() { Placeholder = "Last name", ReturnType = ReturnType.Next };
    private readonly Entry _email = new() { Placeholder = "Reporter email", Keyboard = Keyboard.Email };
    private readonly Entry _password = new() { Placeholder = "Temporary password", IsPassword = true };
    private bool _busy;

    public ReportersPage(BusinessLogic businessLogic)
    {
        _businessLogic = businessLogic;
        Title = "Reporters";
        Background = Color.FromArgb("#85B5DF");

        var createButton = new Button
        {
            Text = "Create reporter account",
            HorizontalOptions = LayoutOptions.Start
        };
        createButton.Clicked += async (_, _) => await CreateReporterAsync();
        var refreshButton = new Button
        {
            Text = "Refresh",
            FontSize = 14,
            Padding = new Thickness(18, 8),
            VerticalOptions = LayoutOptions.Center
        };
        refreshButton.Clicked += async (_, _) => await LoadAsync();
        _search.TextChanged += (_, _) => Render(_loadedReporters, _loadedBuildings);

        var accountForm = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                UiStyle.Heading("Create reporter", 20),
                UiStyle.Divider(),
                _firstName, _lastName, _email, _password, createButton
            }
        };

        var directory = new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                UiStyle.Heading("Reporters and assigned buildings", 20),
                UiStyle.Divider(),
                new Label { Text = "Search by name or ID. Building chips can be added or removed per user.", FontSize = 13, TextColor = Muted },
                _search,
                _rows
            }
        };

        var header = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 18
        };
        header.Add(new VerticalStackLayout
        {
            Spacing = 3,
            Children =
            {
                UiStyle.Heading("Reporters", 30),
                new Label { Text = "Manage reporter accounts and building assignments.", FontSize = 14, TextColor = Color.FromArgb("#475467") }
            }
        });
        header.Add(new HorizontalStackLayout
        {
            Spacing = 8,
            VerticalOptions = LayoutOptions.Center,
            Children = { _status, refreshButton }
        }, 1);

        var content = new VerticalStackLayout
        {
            Padding = new Thickness(22, 18),
            Spacing = 16,
            Children = { header, UiStyle.Card(accountForm), UiStyle.Card(directory) }
        };
        Content = new ScrollView { Content = content };
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_busy) return;
        _busy = true;
        _status.Text = "Loading reporters…";
        try
        {
            var reportersTask = _businessLogic.GetReporterAssignmentsAsync();
            var buildingsTask = _businessLogic.GetBuildingsAsync();
            await Task.WhenAll(reportersTask, buildingsTask);
            _loadedReporters = await reportersTask;
            _loadedBuildings = await buildingsTask;
            Render(_loadedReporters, _loadedBuildings);
            _status.Text = $"{_loadedReporters.Count} reporter(s)";
        }
        catch (Exception)
        {
            _status.Text = "Could not load reporters.";
            await DisplayAlertAsync("Unable to load reporters", "Please try again.", "OK");
        }
        finally { _busy = false; }
    }

    private void Render(IReadOnlyList<ReporterBuildingAssignment> reporters, IReadOnlyList<string> buildings)
    {
        _rows.Children.Clear();
        if (reporters.Count == 0)
        {
            _rows.Children.Add(new Label { Text = "No reporters found.", TextColor = Muted, Padding = 10 });
            return;
        }

        var query = _search.Text?.Trim();
        var visibleReporters = string.IsNullOrWhiteSpace(query)
            ? reporters
            : reporters.Where(item => item.Reporter.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                      item.ReporterId.ToString().Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        if (visibleReporters.Count == 0)
        {
            _rows.Children.Add(new Label { Text = "No users match your search.", TextColor = Muted, Padding = 10 });
            return;
        }

        var buildingOptions = buildings
            .Concat(reporters.SelectMany(item => item.Buildings))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var reporter in visibleReporters)
        {
            var chips = new FlexLayout
            {
                Direction = FlexDirection.Row,
                Wrap = FlexWrap.Wrap,
                AlignItems = FlexAlignItems.Center,
                JustifyContent = FlexJustify.Start
            };

            if (reporter.Buildings.Count == 0)
                chips.Children.Add(new Label { Text = "None assigned", TextColor = Muted, VerticalOptions = LayoutOptions.Center, Margin = new Thickness(4) });

            foreach (var building in reporter.Buildings)
            {
                var removeButton = new Button
                {
                    Text = "×",
                    FontSize = 14,
                    Padding = new Thickness(4, 0),
                    WidthRequest = 26,
                    HeightRequest = 28,
                    MinimumHeightRequest = 28,
                    BackgroundColor = Colors.Transparent,
                    TextColor = Ink
                };
                removeButton.Clicked += async (_, _) =>
                {
                    var remaining = reporter.Buildings
                        .Where(name => !string.Equals(name, building, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    await SaveBuildingSelectionAsync(reporter, remaining);
                };

                var chip = new Border
                {
                    Stroke = Color.FromArgb("#BCD2EA"),
                    BackgroundColor = Color.FromArgb("#DCEBFA"),
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 3 },
                    Padding = new Thickness(8, 2),
                    Margin = new Thickness(3),
                    Content = new HorizontalStackLayout
                    {
                        Spacing = 2,
                        Children =
                        {
                            new Label { Text = building, VerticalOptions = LayoutOptions.Center, TextColor = Ink },
                            removeButton
                        }
                    }
                };
                chips.Children.Add(chip);
            }

            var addButton = new Button
            {
                Text = "+",
                FontSize = 18,
                Padding = new Thickness(8, 0),
                WidthRequest = 38,
                HeightRequest = 34,
                MinimumHeightRequest = 34,
                BackgroundColor = Accent,
                TextColor = Ink,
                BorderColor = Color.FromArgb("#BCD2EA"),
                BorderWidth = 1,
                CornerRadius = 0,
                Margin = new Thickness(3)
            };
            addButton.Clicked += async (_, _) => await AddBuildingAsync(reporter, buildingOptions);
            chips.Children.Add(addButton);

            var grid = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(1.4, GridUnitType.Star)) },
                ColumnSpacing = 16,
                Padding = new Thickness(10, 8)
            };
            grid.Add(new VerticalStackLayout
            {
                Spacing = 3,
                Children =
                {
                    new Label { Text = reporter.Reporter, FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Ink },
                    new Label { Text = $"User ID: {reporter.ReporterId}", FontSize = 11, TextColor = Muted }
                }
            });
            grid.Add(chips, 1);
            _rows.Children.Add(new Border
            {
                Stroke = Color.FromArgb("#E2E8F0"),
                StrokeThickness = 0.5,
                BackgroundColor = Colors.White,
                Content = grid
            });
        }
    }

    private async Task AddBuildingAsync(ReporterBuildingAssignment reporter, IReadOnlyList<string> buildingOptions)
    {
        var available = buildingOptions
            .Where(name => !reporter.Buildings.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToArray();
        if (available.Length == 0)
        {
            await DisplayAlertAsync("No buildings to add", "This reporter is already assigned to every available building.", "OK");
            return;
        }

        var selected = await DisplayActionSheetAsync("Add a building", "Cancel", null, available);
        if (string.IsNullOrWhiteSpace(selected) || string.Equals(selected, "Cancel", StringComparison.Ordinal)) return;

        await SaveBuildingSelectionAsync(reporter,
            reporter.Buildings.Append(selected).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }

    private async Task SaveBuildingSelectionAsync(ReporterBuildingAssignment reporter, IReadOnlyList<string> buildings)
    {
        try
        {
            await _businessLogic.AssignReporterBuildingsAsync(reporter.ReporterId, buildings);
            _status.Text = "Building assignments saved.";
            await LoadAsync();
        }
        catch (Exception)
        {
            await DisplayAlertAsync("Unable to update assignments", "Please try again.", "OK");
        }
    }

    private static string LimitText(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..(maxLength - 3)] + "...";

    private async Task CreateReporterAsync()
    {
        var firstName = _firstName.Text?.Trim() ?? string.Empty;
        var lastName = _lastName.Text?.Trim() ?? string.Empty;
        var email = _email.Text?.Trim() ?? string.Empty;
        var password = _password.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) ||
            string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            await DisplayAlertAsync("Information needed", "Enter a first name, last name, email, and password.", "OK");
            return;
        }
        try
        {
            await _businessLogic.CreateReporterAccountAsync(firstName, lastName, email, password);
            _firstName.Text = string.Empty;
            _lastName.Text = string.Empty;
            _email.Text = string.Empty;
            _password.Text = string.Empty;
            await LoadAsync();
            await DisplayAlertAsync("Reporter created", "The reporter account was created.", "OK");
        }
        catch (Exception e)
        {
            await DisplayAlertAsync("Unable to create reporter", e.ToString(), "OK");
        }
    }
}