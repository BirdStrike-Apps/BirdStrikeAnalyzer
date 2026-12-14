using BirdStrikeAnalyzer.Model;

namespace BirdStrikeAnalyzer;

public sealed class MainPage : ContentPage
{
    private static readonly Color PanelBlue = Color.FromArgb("#85B5DF");
    private static readonly Color AccentBlue = Color.FromArgb("#5C8DB8");
    private static readonly Color Ink = Color.FromArgb("#101820");
    private static readonly Color Muted = Color.FromArgb("#64748B");

    private readonly BusinessLogic _businessLogic;
    private readonly GeoapifyMapView _homeMap;
    private readonly Label _connectionStatus = new() { Text = "Connecting to Supabase…", TextColor = Muted, FontSize = 12, VerticalOptions = LayoutOptions.Center };
    private readonly VerticalStackLayout _todoList = new() { Spacing = 10 };
    private readonly Label _todoCount = new() { FontSize = 13, TextColor = Muted };
    private readonly VerticalStackLayout _reportersTable = new() { Spacing = 0 };
    private readonly VerticalStackLayout _buildingsTable = new() { Spacing = 0 };
    private readonly Grid _reportOverlay = new() { IsVisible = false, BackgroundColor = Color.FromArgb("#99000000"), Padding = 18, ZIndex = 100 };
    private bool _loading;

    public MainPage(BusinessLogic businessLogic)
    {
        _businessLogic = businessLogic;
        Title = "Home";
        Background = Color.FromArgb("#85B5DF");

        var connect = new Button { Text = "Refresh data", BackgroundColor = PanelBlue, TextColor = Ink, CornerRadius = 0, Padding = new Thickness(14, 6), MinimumHeightRequest = 36 };
        connect.Clicked += async (_, _) => await LoadDashboardAsync();
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 12, Padding = new Thickness(20, 14), BackgroundColor = PanelBlue };
        header.Add(new Label { Text = "BirdStrike Analyzer", FontSize = 25, FontAttributes = FontAttributes.Bold, TextColor = Ink, VerticalOptions = LayoutOptions.Center });
        header.Add(new HorizontalStackLayout { Spacing = 10, VerticalOptions = LayoutOptions.Center, Children = { _connectionStatus, connect } }, 1);

        _homeMap = new GeoapifyMapView { MinimumHeightRequest = 0, BackgroundColor = Colors.White, HorizontalOptions = LayoutOptions.Fill, VerticalOptions = LayoutOptions.Fill };
        var mapTap = new TapGestureRecognizer();
        mapTap.Tapped += async (_, _) => await Shell.Current.GoToAsync("//mapview");
        _homeMap.GestureRecognizers.Add(mapTap);

        var mapPanelContent = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) }, RowSpacing = 10, VerticalOptions = LayoutOptions.Fill };
        mapPanelContent.Add(Heading("Confirmed strikes by building"));
        mapPanelContent.Add(_homeMap, 0, 1);
        var mapPanel = new Border
        {
            BackgroundColor = Colors.White,
            Stroke = Colors.Transparent,
            Padding = new Thickness(16),
            VerticalOptions = LayoutOptions.Fill,
            Content = mapPanelContent
        };
        var leftColumn = new Grid { RowDefinitions = { new RowDefinition(GridLength.Star) }, VerticalOptions = LayoutOptions.Fill };
        leftColumn.Add(mapPanel);

        // Give the reporter directory more room while keeping its rows inside
        // the card independently scrollable.
        var reportersList = new ScrollView
        {
            Content = _reportersTable,
            VerticalOptions = LayoutOptions.Fill,
            HeightRequest = 340,
            MinimumHeightRequest = 0,
            VerticalScrollBarVisibility = ScrollBarVisibility.Always
        };
        var reporterPanel = Panel(Heading("Reporters"), reportersList);
        reporterPanel.HeightRequest = 420;
        reporterPanel.VerticalOptions = LayoutOptions.Start;
        // Keep this dashboard card bounded so a large building list does not
        // increase the page height; only the rows inside the card scroll.
        var confirmedList = new ScrollView
        {
            Content = _buildingsTable,
            VerticalOptions = LayoutOptions.Fill,
            HeightRequest = 220
        };
        var confirmedPanel = Panel(Heading("Confirmed Strikes — past 30 days"), confirmedList);
        confirmedPanel.HeightRequest = 280;
        confirmedPanel.VerticalOptions = LayoutOptions.Start;
        var middleColumn = new VerticalStackLayout { Spacing = 16, Children = { reporterPanel, confirmedPanel } };

        var todoContent = new Grid { RowSpacing = 10, RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) }, VerticalOptions = LayoutOptions.Fill };
        todoContent.Add(new Label { Text = "To-Do", FontSize = 23, FontAttributes = FontAttributes.Bold, TextColor = Ink });
        todoContent.Add(new Label { Text = "Submissions awaiting confirmation", FontSize = 13, TextColor = Muted }, 0, 1);
        todoContent.Add(_todoCount, 0, 2);
        todoContent.Add(new ScrollView { VerticalOptions = LayoutOptions.Fill, Content = _todoList }, 0, 3);
        var todoScroll = (ScrollView)todoContent.Children[3];
        todoScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Always;
        todoScroll.VerticalOptions = LayoutOptions.Fill;
        var todoColumn = UiStyle.Card(todoContent);
        todoColumn.VerticalOptions = LayoutOptions.Fill;

        var body = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(3, GridUnitType.Star)), new ColumnDefinition(new GridLength(300)), new ColumnDefinition(new GridLength(300)) },
            RowDefinitions = { new RowDefinition(GridLength.Star) },
            ColumnSpacing = 16,
            Padding = new Thickness(20),
            VerticalOptions = LayoutOptions.Fill
        };
        body.Add(leftColumn);
        body.Add(middleColumn, 1);
        body.Add(todoColumn, 2);

        var pageGrid = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) }, Children = { header }, VerticalOptions = LayoutOptions.Fill };
        pageGrid.Add(body, 0, 1);
        pageGrid.Children.Add(_reportOverlay);
        Grid.SetRowSpan(_reportOverlay, 2);
        Content = pageGrid;
        Appearing += async (_, _) => await LoadDashboardAsync();
    }

    private static Label Heading(string text) => new() { Text = text, FontSize = 20, TextColor = Ink };

    private static Border Panel(View heading, View content) => new()
    {
        BackgroundColor = Colors.White,
        Stroke = Colors.Transparent,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 3 },
        Padding = new Thickness(16),
        Shadow = new Shadow { Brush = Colors.Black, Opacity = 0.14f, Offset = new Point(0, 2), Radius = 4 },
        Content = new VerticalStackLayout { Spacing = 10, Children = { heading, content } }
    };

    private async Task LoadDashboardAsync()
    {
        if (_loading) return;
        _loading = true;
        _connectionStatus.Text = "Loading Supabase data…";
        try
        {
            var pendingTask = _businessLogic.GetPendingReportsAsync();
            var reportersTask = _businessLogic.GetReporterAssignmentsAsync();
            var buildingsTask = _businessLogic.GetBuildingConfirmationsLast30DaysAsync();
            var mapTask = _businessLogic.GetBuildingHotspotsAsync();
            await Task.WhenAll(pendingTask, reportersTask, buildingsTask, mapTask);

            RenderTodoList(await pendingTask);
            RenderReporters(await reportersTask);
            RenderBuildingCounts(await buildingsTask);
            _homeMap.Show(await mapTask);
            _connectionStatus.Text = "Supabase data loaded.";
        }
        catch (Exception ex)
        {
            _connectionStatus.Text = "Supabase load failed.";
            await DisplayAlertAsync("Unable to load dashboard", ex.Message, "OK");
        }
        finally { _loading = false; }
    }

    private void RenderReporters(IReadOnlyList<ReporterBuildingAssignment> reporters)
    {
        _reportersTable.Children.Clear();
        AddTableHeader(_reportersTable, "Reporter", "Assigned buildings");
        if (reporters.Count == 0) _reportersTable.Children.Add(EmptyRow("No reporters found."));
        foreach (var reporter in reporters) AddTableRow(_reportersTable, reporter.Reporter, LimitBuildingText(reporter.BuildingDisplay, 44),
            () => Shell.Current.GoToAsync("//reporters"));
    }

    private static string LimitBuildingText(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..(maxLength - 3)] + "...";
    private void RenderBuildingCounts(IReadOnlyList<BuildingConfirmationCount> buildings)
    {
        _buildingsTable.Children.Clear();
        AddTableHeader(_buildingsTable, "Building", "Confirmed");
        if (buildings.Count == 0) _buildingsTable.Children.Add(EmptyRow("No buildings found."));
        foreach (var building in buildings) AddTableRow(_buildingsTable, building.Building, building.Count.ToString());
    }

    private static void AddTableHeader(VerticalStackLayout table, string first, string second)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(1, GridUnitType.Auto)) }, Padding = new Thickness(8, 9), BackgroundColor = Color.FromArgb("#EAF3FC") };
        grid.Add(new Label { Text = first, FontAttributes = FontAttributes.Bold, FontSize = 12, TextColor = Ink });
        grid.Add(new Label { Text = second, FontAttributes = FontAttributes.Bold, FontSize = 12, TextColor = Ink, HorizontalTextAlignment = TextAlignment.End }, 1);
        table.Children.Add(grid);
    }

    private static void AddTableRow(VerticalStackLayout table, string first, string second, Func<Task>? onTap = null)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(1, GridUnitType.Auto)) }, Padding = new Thickness(8, 9), ColumnSpacing = 8 };
        grid.Add(new Label { Text = first, FontSize = 13, TextColor = Ink, VerticalTextAlignment = TextAlignment.Center });
        grid.Add(new Label { Text = second, FontSize = 13, TextColor = Ink, HorizontalTextAlignment = TextAlignment.End, VerticalTextAlignment = TextAlignment.Center });
        var row = new Border { Stroke = Color.FromArgb("#E2E8F0"), StrokeThickness = 0.5, Content = grid };
        if (onTap is not null)
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await onTap();
            row.GestureRecognizers.Add(tap);
        }
        table.Children.Add(row);
    }

    private static View EmptyRow(string text) => new Label { Text = text, TextColor = Muted, FontSize = 13, Padding = new Thickness(8) };

    private void RenderTodoList(IReadOnlyList<AnalyzerReport> reports)
    {
        _todoList.Children.Clear();
        _todoCount.Text = $"{reports.Count} submission(s) need review";
        if (reports.Count == 0)
        {
            _todoList.Children.Add(new Label { Text = "All submissions are confirmed.", TextColor = Muted });
            return;
        }

        foreach (var report in reports)
        {
            var details = new VerticalStackLayout { Spacing = 5, Children =
            {
                new Label { Text = report.Reporter, FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Ink },
                new Label { Text = report.ReportDateText, FontSize = 13, TextColor = Ink },
                new Label { Text = report.ReportTimeText, FontSize = 13, TextColor = Ink },
                new Label { Text = $"{report.Building} — {report.Door}", FontSize = 12, TextColor = Muted },
                new Label { Text = "Select to review report", FontSize = 12, TextColor = AccentBlue }
            }};
            var card = new Border
            {
                BackgroundColor = Colors.White,
                Stroke = Color.FromArgb("#D5E2EF"),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 3 },
                Padding = 12,
                Content = details
            };
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await ShowReportPopupAsync(report);
            card.GestureRecognizers.Add(tap);
            _todoList.Children.Add(card);
        }
    }

    private async Task ShowReportPopupAsync(AnalyzerReport report)
    {
        var photoStack = new VerticalStackLayout { Spacing = 10 };
        System.Diagnostics.Debug.WriteLine($"Opening report {report.Id}: {report.PhotoUrls.Count} photo path(s) found.");
        if (report.PhotoUrls.Count == 0)
        {
            photoStack.Children.Add(new Label { Text = "No photos are attached to this report.", TextColor = Muted });
        }
        else
        {
            foreach (var path in report.PhotoUrls)
            {
                try
                {
                    var url = await _businessLogic.GetPhotoUrlAsync(path);
                    if (!Uri.TryCreate(url, UriKind.Absolute, out var imageUri))
                        throw new InvalidOperationException("Supabase returned an invalid photo URL.");
                    var image = new Image
                    {
                        Source = ImageSource.FromUri(imageUri),
                        Aspect = Aspect.AspectFit,
                        HeightRequest = 240,
                        HorizontalOptions = LayoutOptions.Fill
                    };
                    photoStack.Children.Add(image);
                    System.Diagnostics.Debug.WriteLine($"Created display URL for report {report.Id} photo.");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Could not prepare report photo for report {report.Id}: {ex}");
                    photoStack.Children.Add(new Label { Text = $"Photo unavailable: {ex.Message}", TextColor = Color.FromArgb("#B42318") });
                }
            }
        }

        var confirmButton = new Button { Text = "Confirm report", BackgroundColor = PanelBlue, TextColor = Ink, FontAttributes = FontAttributes.Bold };
        var closeButton = new Button { Text = "Close", BackgroundColor = Colors.Transparent, TextColor = Muted };
        var popupCard = new Border
        {
            BackgroundColor = Colors.White,
            Stroke = Color.FromArgb("#D5E2EF"),
            StrokeThickness = 1,
            Padding = 20,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center,
            MaximumWidthRequest = 620,
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    new Label { Text = "Report awaiting confirmation", FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Ink },
                    new Label { Text = $"Reporter: {report.Reporter}", FontSize = 15, TextColor = Ink },
                    new Label { Text = $"Date: {report.ReportedAt.ToLocalTime():MMM d, yyyy}", FontSize = 14 },
                    new Label { Text = $"Time: {report.ReportedAt.ToLocalTime():h:mm tt}", FontSize = 14 },
                    new Label { Text = $"Location: {report.Building} — {report.Door}", FontSize = 14 },
                    new Label { Text = string.IsNullOrWhiteSpace(report.Notes) ? "Reporter notes: None" : $"Reporter notes: {report.Notes}", FontSize = 14 },
                    new ScrollView { Content = photoStack, HeightRequest = 280 },
                    confirmButton,
                    closeButton
                }
            }
        };

        _reportOverlay.Children.Clear();
        _reportOverlay.Children.Add(popupCard);
        _reportOverlay.IsVisible = true;

        closeButton.Clicked += (_, _) =>
        {
            _reportOverlay.IsVisible = false;
            _reportOverlay.Children.Clear();
        };
        confirmButton.Clicked += async (_, _) =>
        {
            confirmButton.IsEnabled = false;
            confirmButton.Text = "Confirming…";
            try
            {
                await _businessLogic.ConfirmReportAsync(report.Id);
                _reportOverlay.IsVisible = false;
                _reportOverlay.Children.Clear();
                await LoadDashboardAsync();
            }
            catch (Exception ex)
            {
                confirmButton.IsEnabled = true;
                confirmButton.Text = "Confirm report";
                await DisplayAlertAsync("Unable to confirm report", ex.Message, "OK");
            }
        };
    }

    private async Task ConfirmAsync(Guid submissionId)
    {
        try
        {
            await _businessLogic.ConfirmReportAsync(submissionId);
            await LoadDashboardAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to confirm report", ex.Message, "OK");
        }
    }
}
