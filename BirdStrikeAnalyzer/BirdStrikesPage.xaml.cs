using System.Text;
using System.Globalization;
using BirdStrikeAnalyzer.Model;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Storage;

namespace BirdStrikeAnalyzer;

public partial class BirdStrikesPage : ContentPage
{
    private static readonly Color Ink = Color.FromArgb("#101820");
    private static readonly Color Muted = Color.FromArgb("#64748B");
    private static readonly Color HeaderBlue = Color.FromArgb("#EAF3FC");
    private readonly BusinessLogic _businessLogic;
    private readonly List<BirdStrikeReportRow> _allReports = new();
    private bool _filtersApplied;
    private bool _isLoading;

    private static readonly ReportColumn[] Columns =
    {
        new("Submission ID", 245, report => report.SubmissionId.ToString()),
        new("Reporter", 190, report => report.Reporter),
        new("Reporter ID", 245, report => report.ReporterId?.ToString() ?? "—"),
        new("Building Door ID", 245, report => report.BuildingDoorId.ToString()),
        new("Building", 220, report => report.Building),
        new("Building — Door", 260, FormatDoor),
        new("Date", 145, report => report.DateText),
        new("Time", 125, report => report.TimeText),
        new("Notes", 320, report => report.Notes),
        new("Confirmation", 150, report => report.IsConfirmed ? "Confirmed" : "Needs review"),
        new("Photos", 100, report => report.PhotoCount.ToString(CultureInfo.CurrentCulture))
    };

    public BirdStrikesPage(BusinessLogic businessLogic)
    {
        InitializeComponent();
        _businessLogic = businessLogic;
        Background = Color.FromArgb("#85B5DF");
        StartDate.Date = DateTime.Today.AddYears(-100);
        EndDate.Date = DateTime.Today;
        StartTime.Time = TimeSpan.Zero;
        EndTime.Time = new TimeSpan(23, 59, 59);
        ConfirmationFilter.SelectedIndex = 0;
        RenderTable(Array.Empty<BirdStrikeReportRow>());
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_businessLogic.IsAnalyzerAuthenticated && !_isLoading && _allReports.Count == 0)
            await LoadReportsAsync();
        else if (!_businessLogic.IsAnalyzerAuthenticated)
            SetStatus("Analyzer login is required to load reports.");
    }

    private void OnFilterClicked(object? sender, EventArgs e)
    {
        FilterPanel.IsVisible = !FilterPanel.IsVisible;
        FilterButton.Text = FilterPanel.IsVisible ? "Close filters" : "Filter";
    }

    private async void OnRefreshClicked(object? sender, EventArgs e) => await LoadReportsAsync();

    private void OnDateFilterToggled(object? sender, ToggledEventArgs e)
    {
        StartDate.IsEnabled = e.Value;
        EndDate.IsEnabled = e.Value;
        StartTime.IsEnabled = e.Value;
        EndTime.IsEnabled = e.Value;
    }

    private void OnClearFiltersClicked(object? sender, EventArgs e)
    {
        ResetFilterInputs();
        _filtersApplied = false;
        FilterPanel.IsVisible = false;
        FilterButton.Text = "Filter";
        RenderFilteredTable();
    }

    private async void OnApplyFiltersClicked(object? sender, EventArgs e)
    {
        if (UseDateRangeFilter.IsToggled && StartDate.Date + StartTime.Time > EndDate.Date + EndTime.Time)
        {
            await DisplayAlertAsync("Check the date range", "The start date and time must be earlier than the end date and time.", "OK");
            return;
        }

        if (!TryGetPhotoCountBounds(out _, out _))
        {
            await DisplayAlertAsync("Check the photo count", "Enter whole, non-negative numbers, with the minimum no greater than the maximum.", "OK");
            return;
        }

        _filtersApplied = true;
        FilterPanel.IsVisible = false;
        FilterButton.Text = "Filter";
        RenderFilteredTable();
    }

    private async Task LoadReportsAsync()
    {
        if (_isLoading)
            return;
        if (!_businessLogic.IsAnalyzerAuthenticated)
        {
            SetStatus("Analyzer login is required to load reports.");
            return;
        }

        _isLoading = true;
        SetStatus("Loading reports…");
        RefreshButton.IsEnabled = false;
        try
        {
            // The database layer supplies the raw submission fields. The business layer
            // enriches them with reporter names, building/door labels, confirmation and photos.
            var submissionsTask = _businessLogic.GetBirdStrikeSubmissionsAsync(null, null, null, null);
            var detailsTask = _businessLogic.GetAnalyzerReportsAsync();
            await Task.WhenAll(submissionsTask, detailsTask);

            var details = (await detailsTask).ToDictionary(item => item.Id);
            _allReports.Clear();
            foreach (var submission in await submissionsTask)
            {
                details.TryGetValue(submission.SubmissionId, out var detail);
                _allReports.Add(new BirdStrikeReportRow
                {
                    SubmissionId = submission.SubmissionId,
                    ReporterId = submission.ReporterId,
                    BuildingDoorId = submission.BuildingDoorId,
                    Reporter = detail?.Reporter ?? "Unknown reporter",
                    Building = detail?.Building ?? "Unknown building",
                    Door = detail?.Door ?? "Unknown door",
                    ReportDate = submission.ReportDate,
                    ReportTime = submission.ReportTime,
                    Notes = submission.ReporterNotes ?? string.Empty,
                    IsConfirmed = detail?.IsConfirmed ?? false,
                    PhotoUrls = detail?.PhotoUrls ?? Array.Empty<string>(),
                    PhotoCount = detail?.PhotoUrls.Count ?? 0
                });
            }

            _allReports.Sort((left, right) => GetReportDateTime(right).CompareTo(GetReportDateTime(left)));
            RenderFilteredTable();
            SetStatus("Reports loaded");
        }
        catch (Exception ex)
        {
            _allReports.Clear();
            RenderTable(Array.Empty<BirdStrikeReportRow>());
            SetStatus("Reports could not be loaded.");
            await DisplayAlertAsync("Unable to load bird strike reports", ex.Message, "OK");
        }
        finally
        {
            _isLoading = false;
            RefreshButton.IsEnabled = true;
        }
    }

    private void RenderFilteredTable()
    {
        var rows = GetVisibleReports().ToList();
        RenderTable(rows);
        ResultCountLabel.Text = $"{rows.Count} of {_allReports.Count} reports";
    }

    private void RenderTable(IReadOnlyList<BirdStrikeReportRow> reports)
    {
        ReportsTable.Children.Clear();
        ReportsTable.ColumnDefinitions.Clear();
        ReportsTable.RowDefinitions.Clear();

        foreach (var column in Columns)
            ReportsTable.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(column.Width)));
        ReportsTable.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (var columnIndex = 0; columnIndex < Columns.Length; columnIndex++)
        {
            var header = new Border
            {
                BackgroundColor = HeaderBlue,
                Stroke = Color.FromArgb("#D5E3F0"),
                StrokeThickness = 1,
                Padding = new Thickness(10, 11),
                Content = new Label
                {
                    Text = Columns[columnIndex].Name,
                    FontAttributes = FontAttributes.Bold,
                    FontSize = 12,
                    TextColor = Ink,
                    LineBreakMode = LineBreakMode.NoWrap
                }
            };
            AddToTable(header, columnIndex, 0);
        }

        if (reports.Count == 0)
        {
            ReportsTable.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var message = new Border
            {
                BackgroundColor = Colors.White,
                Stroke = Color.FromArgb("#E2E8F0"),
                Padding = 14,
                Content = new Label
                {
                    Text = _allReports.Count == 0 ? "No bird strike reports found." : "No reports match these filters.",
                    TextColor = Muted,
                    FontSize = 14
                }
            };
            Grid.SetColumnSpan(message, Columns.Length);
            AddToTable(message, 0, 1);
            return;
        }

        for (var rowIndex = 0; rowIndex < reports.Count; rowIndex++)
        {
            var row = rowIndex + 1;
            ReportsTable.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var columnIndex = 0; columnIndex < Columns.Length; columnIndex++)
            {
                var background = rowIndex % 2 == 0 ? Colors.White : Color.FromArgb("#F8FAFD");
                var cell = new Border
                {
                    BackgroundColor = background,
                    Stroke = Color.FromArgb("#E2E8F0"),
                    StrokeThickness = 0.75,
                    Padding = new Thickness(10, 9),
                    Content = new Label
                    {
                        Text = Columns[columnIndex].Value(reports[rowIndex]),
                        FontSize = 12,
                        TextColor = Ink,
                        LineBreakMode = columnIndex == 8 ? LineBreakMode.WordWrap : LineBreakMode.NoWrap,
                        MaximumWidthRequest = Columns[columnIndex].Width - 20
                    }
                };
                var tap = new TapGestureRecognizer();
                var selectedReport = reports[rowIndex];
                tap.Tapped += async (_, _) => await ShowReportPopupAsync(selectedReport);
                cell.GestureRecognizers.Add(tap);
                AddToTable(cell, columnIndex, row);
            }
        }
    }

    private async void OnExportClicked(object? sender, EventArgs e)
    {
        var rows = GetVisibleReports().ToList();
        if (rows.Count == 0)
        {
            await DisplayAlertAsync("Nothing to export", "There are no visible reports to export.", "OK");
            return;
        }

        try
        {
            var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            var csv = BuildCsv(rows);
            var csvBytes = utf8WithBom.GetPreamble().Concat(utf8WithBom.GetBytes(csv)).ToArray();
            await SaveExportAsync(csvBytes, "BirdStrikeReports.csv", "CSV file", "text/csv");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to export reports", ex.Message, "OK");
        }
    }

    private IEnumerable<BirdStrikeReportRow> GetVisibleReports()
    {
        if (!_filtersApplied)
            return _allReports;

        IEnumerable<BirdStrikeReportRow> query = _allReports;
        if (UseDateRangeFilter.IsToggled)
        {
            var start = StartDate.Date + StartTime.Time;
            var end = EndDate.Date + EndTime.Time;
            query = query.Where(report => GetReportDateTime(report) >= start && GetReportDateTime(report) <= end);
        }

        var submissionIdQuery = SubmissionIdFilter.Text?.Trim();
        var reporterNameQuery = ReporterNameFilter.Text?.Trim();
        var reporterQuery = ReporterFilter.Text?.Trim();
        var buildingDoorIdQuery = BuildingDoorIdFilter.Text?.Trim();
        var buildingQuery = BuildingFilter.Text?.Trim();
        var doorQuery = DoorFilter.Text?.Trim();
        var notesQuery = NotesFilter.Text?.Trim();
        var status = ConfirmationFilter.SelectedIndex;
        TryGetPhotoCountBounds(out var minPhotos, out var maxPhotos);

        if (!string.IsNullOrWhiteSpace(submissionIdQuery))
            query = query.Where(report => report.SubmissionId.ToString().Contains(submissionIdQuery, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(reporterNameQuery))
            query = query.Where(report => report.Reporter.Contains(reporterNameQuery, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(reporterQuery))
            query = query.Where(report => (report.ReporterId?.ToString() ?? string.Empty).Contains(reporterQuery, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(buildingDoorIdQuery))
            query = query.Where(report => report.BuildingDoorId.ToString().Contains(buildingDoorIdQuery, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(buildingQuery))
            query = query.Where(report => report.Building.Contains(buildingQuery, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(doorQuery))
            query = query.Where(report => report.Door.Contains(doorQuery, StringComparison.OrdinalIgnoreCase)
                || FormatDoor(report).Contains(doorQuery, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(notesQuery))
            query = query.Where(report => report.Notes.Contains(notesQuery, StringComparison.OrdinalIgnoreCase));
        if (status == 1) query = query.Where(report => report.IsConfirmed);
        else if (status == 2) query = query.Where(report => !report.IsConfirmed);
        if (minPhotos is { } minimum) query = query.Where(report => report.PhotoCount >= minimum);
        if (maxPhotos is { } maximum) query = query.Where(report => report.PhotoCount <= maximum);
        return query;
    }

    private static string BuildCsv(IReadOnlyList<BirdStrikeReportRow> reports)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(",", Columns.Select(column => EscapeCsv(column.Name))));
        foreach (var report in reports)
            builder.AppendLine(string.Join(",", Columns.Select(column => EscapeCsv(column.Value(report)))));
        return builder.ToString();
    }

    private void ResetFilterInputs()
    {
        StartDate.Date = DateTime.Today.AddYears(-100);
        EndDate.Date = DateTime.Today;
        StartTime.Time = TimeSpan.Zero;
        EndTime.Time = new TimeSpan(23, 59, 59);
        UseDateRangeFilter.IsToggled = false;
        ReporterFilter.Text = string.Empty;
        SubmissionIdFilter.Text = string.Empty;
        ReporterNameFilter.Text = string.Empty;
        BuildingDoorIdFilter.Text = string.Empty;
        BuildingFilter.Text = string.Empty;
        DoorFilter.Text = string.Empty;
        NotesFilter.Text = string.Empty;
        ConfirmationFilter.SelectedIndex = 0;
        MinPhotoCountFilter.Text = string.Empty;
        MaxPhotoCountFilter.Text = string.Empty;
    }

    private bool TryGetPhotoCountBounds(out int? minimum, out int? maximum)
    {
        minimum = null;
        maximum = null;
        if (!TryParseOptionalCount(MinPhotoCountFilter.Text, out minimum)
            || !TryParseOptionalCount(MaxPhotoCountFilter.Text, out maximum))
            return false;

        return minimum is null || maximum is null || minimum.Value <= maximum.Value;
    }

    private static bool TryParseOptionalCount(string? text, out int? count)
    {
        count = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed < 0)
            return false;

        count = parsed;
        return true;
    }

    private void SetStatus(string message) => StatusLabel.Text = message;

    private static DateTime GetReportDateTime(BirdStrikeReportRow report) =>
        (report.ReportDate ?? DateTime.MinValue).Date + (report.ReportTime ?? TimeSpan.Zero);

    private static string EscapeCsv(string? value)
    {
        value ??= string.Empty;
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    private static string FormatDoor(BirdStrikeReportRow report)
    {
        var building = string.IsNullOrWhiteSpace(report.Building) ? "(No building)" : report.Building.Trim();
        var door = string.IsNullOrWhiteSpace(report.Door) ? "(No door)" : report.Door.Trim();
        return $"{building} — {door}";
    }

    private async Task ShowReportPopupAsync(BirdStrikeReportRow report)
    {
        var photoStack = ReportPhotoGallery.Create(report.PhotoUrls, Muted);
        var closeButton = new Button
        {
            Text = "Close",
            BackgroundColor = Color.FromArgb("#85B5DF"),
            TextColor = Ink,
            FontAttributes = FontAttributes.Bold
        };
        var popupPage = new ContentPage
        {
            BackgroundColor = Color.FromArgb("#66000000"),
            Content = new Grid
            {
                Padding = new Thickness(18),
                Children =
                {
                    new Border
                    {
                        BackgroundColor = Colors.White,
                        Stroke = Color.FromArgb("#D5E2EF"),
                        StrokeThickness = 1,
                        Padding = 20,
                        VerticalOptions = LayoutOptions.Center,
                        HorizontalOptions = LayoutOptions.Center,
                        MaximumWidthRequest = 700,
                        MaximumHeightRequest = 760,
                        Content = new VerticalStackLayout
                        {
                            Spacing = 12,
                            Children =
                            {
                                new Label { Text = "Bird Strike Report", FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Ink },
                                new Label { Text = $"Submission ID: {report.SubmissionId}", FontSize = 13, TextColor = Muted },
                                new Label { Text = $"Reporter: {report.Reporter}", FontSize = 15, TextColor = Ink },
                                new Label { Text = $"Reporter ID: {report.ReporterId?.ToString() ?? "Not provided"}", FontSize = 13, TextColor = Muted },
                                new Label { Text = $"Location: {FormatDoor(report)}", FontSize = 14, TextColor = Ink },
                                new Label { Text = $"Building door ID: {report.BuildingDoorId}", FontSize = 12, TextColor = Muted },
                                new Label { Text = $"Date: {report.DateText}     Time: {report.TimeText}", FontSize = 14, TextColor = Ink },
                                new Label { Text = $"Confirmation: {(report.IsConfirmed ? "Confirmed" : "Needs review")}", FontSize = 14, TextColor = Ink },
                                new Label { Text = string.IsNullOrWhiteSpace(report.Notes) ? "Reporter notes: None" : $"Reporter notes: {report.Notes}", FontSize = 14, TextColor = Ink },
                                new Label { Text = $"Photos ({report.PhotoUrls.Count})", FontSize = 16, FontAttributes = FontAttributes.Bold, TextColor = Ink },
                                new ScrollView { Content = photoStack, HeightRequest = 260 },
                                closeButton
                            }
                        }
                    }
                }
            }
        };

        closeButton.Clicked += async (_, _) => await Navigation.PopModalAsync();
        await Navigation.PushModalAsync(popupPage);
    }

    private async Task<bool> SaveExportAsync(byte[] contents, string fileName, string fileType, string contentType)
    {
        var extension = Path.GetExtension(fileName);
        var uniqueFileName = $"{Path.GetFileNameWithoutExtension(fileName)}_{DateTime.Now:yyyyMMdd_HHmmss_fff}{extension}";
#if WINDOWS
        var window = Application.Current?.Windows.FirstOrDefault();
        if (window?.Handler?.PlatformView is not Microsoft.UI.Xaml.Window nativeWindow)
            throw new InvalidOperationException("The save window is unavailable.");

        var picker = new Windows.Storage.Pickers.FileSavePicker
        {
            SuggestedFileName = Path.GetFileNameWithoutExtension(uniqueFileName)
        };
        picker.FileTypeChoices.Add(fileType, new List<string> { extension });
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(nativeWindow));
        var file = await picker.PickSaveFileAsync();
        if (file is null)
            return false;

        await Windows.Storage.FileIO.WriteBytesAsync(file, contents);
        await DisplayAlertAsync("Export complete", $"Saved {file.Name}.", "OK");
#else
        var path = Path.Combine(FileSystem.CacheDirectory, uniqueFileName);
        await File.WriteAllBytesAsync(path, contents);
        await Microsoft.Maui.ApplicationModel.DataTransfer.Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = $"Export {uniqueFileName}",
            File = new ShareFile(path, contentType)
        });
#endif
        return true;
    }

    private void AddToTable(View view, int column, int row)
    {
        Grid.SetColumn(view, column);
        Grid.SetRow(view, row);
        ReportsTable.Children.Add(view);
    }

    private sealed record ReportColumn(string Name, double Width, Func<BirdStrikeReportRow, string> Value);

    private sealed class BirdStrikeReportRow
    {
        public Guid SubmissionId { get; init; }
        public Guid? ReporterId { get; init; }
        public Guid BuildingDoorId { get; init; }
        public string Reporter { get; init; } = "Unknown reporter";
        public string Building { get; init; } = "Unknown building";
        public string Door { get; init; } = "Unknown door";
        public DateTime? ReportDate { get; init; }
        public TimeSpan? ReportTime { get; init; }
        public string Notes { get; init; } = string.Empty;
        public bool IsConfirmed { get; init; }
        public int PhotoCount { get; init; }
        public IReadOnlyList<string> PhotoUrls { get; init; } = Array.Empty<string>();
        public string DateText => ReportDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Not provided";
        public string TimeText => ReportTime?.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture) ?? "Not provided";
    }
}
