using Microsoft.Maui.Graphics;
using System.Globalization;
using System.Text;
using BirdStrikeAnalyzer.Model;

namespace BirdStrikeAnalyzer;

/// <summary>
/// Desktop analyzer dashboard. Report data and confirmation are handled by the business layer.
/// </summary>
public sealed class AnalyzerPage : ContentPage
{
    private readonly BusinessLogic _businessLogic;
    private readonly List<AnalyzerReport> _reports = new();
    private readonly List<AnalyzerReport> _pendingReports = new();
    private readonly Label _graphAxesLabel = new() { FontSize = 12, TextColor = Color.FromArgb("#475467"), VerticalOptions = LayoutOptions.Center };
    private readonly AnalyzerChartDrawable _chart = new();
    private readonly GraphicsView _chartView;
    private readonly Grid _tableGrid = new() { ColumnSpacing = 0, RowSpacing = 0 };
    private readonly VerticalStackLayout _todoList = new() { Spacing = 10 };
    private readonly Label _todoCount = new() { FontSize = 13, TextColor = Color.FromArgb("#64748B") };
    private readonly Label _dataStatus = new() { FontSize = 12, TextColor = Color.FromArgb("#64748B") };

    private static readonly IReadOnlyList<AnalyzerColumn> AvailableColumns = new List<AnalyzerColumn>
    {
        new("Reporter", report => report.Reporter, report => report.Reporter),
        new("Building", report => report.Building, report => report.Building),
        new("Door", FormatDoor, FormatDoor),
        new("Date", report => report.ReportedAt.ToLocalTime().ToString("MMM d, yyyy", CultureInfo.CurrentCulture), report => report.ReportedAt.ToLocalTime().ToString("yyyyMMdd"), report => report.ReportedAt.ToLocalTime().Date.ToOADate()),
        new("Time", report => report.ReportedAt.ToLocalTime().ToString("h:mm tt"), report => report.ReportedAt.ToLocalTime().ToString("HHmm")),
        new("Notes", report => report.Notes, report => report.Notes),
        new("Status", report => report.IsConfirmed ? "Confirmed" : "Needs review", report => report.IsConfirmed ? "1" : "0")
    };

    private readonly List<ColumnSelection> _selectedColumns = new();
    private ColumnSelection? _sortColumn;
    private bool _sortAscending = true;

    public AnalyzerPage(BusinessLogic businessLogic)
    {
        _businessLogic = businessLogic;
        Title = "Analyzer";
        Background = Color.FromArgb("#85B5DF");

        _chartView = new GraphicsView
        {
            Drawable = _chart,
            HeightRequest = 280,
            BackgroundColor = Colors.White,
            HorizontalOptions = LayoutOptions.Fill
        };
        var pointer = new PointerGestureRecognizer();
        pointer.PointerMoved += (_, args) =>
        {
            var position = args.GetPosition(_chartView);
            _chart.HoverPosition = position is { } point ? new PointF((float)point.X, (float)point.Y) : null;
            _chartView.Invalidate();
        };
        pointer.PointerExited += (_, _) =>
        {
            _chart.HoverPosition = null;
            _chartView.Invalidate();
        };
        _chartView.GestureRecognizers.Add(pointer);

        _selectedColumns.AddRange(new[]
        {
            new ColumnSelection(AvailableColumns[0]),
            new ColumnSelection(AvailableColumns[1]),
            new ColumnSelection(AvailableColumns[2]),
            new ColumnSelection(AvailableColumns[3])
        });

        Content = BuildDesktopLayout();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    private View BuildDesktopLayout()
    {
        var root = new Grid
        {
            Padding = new Thickness(22, 18),
            RowSpacing = 16,
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Star }
            }
        };

        var header = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Star },
                new ColumnDefinition { Width = GridLength.Auto }
            },
            ColumnSpacing = 18
        };
        header.Children.Add(new VerticalStackLayout
        {
            Spacing = 3,
            Children =
            {
                UiStyle.Heading("Analyzer", 30),
                new Label { Text = "Birdstrike reports and trends", FontSize = 14, TextColor = Color.FromArgb("#475467") }
            }
        });
        var refreshButton = new Button
        {
            Text = "Refresh",
            FontSize = 14,
            Padding = new Thickness(18, 8),
            VerticalOptions = LayoutOptions.Center
        };
        refreshButton.Clicked += async (_, _) => await LoadAsync();
        var headerActions = new HorizontalStackLayout
        {
            Spacing = 8,
            VerticalOptions = LayoutOptions.Center,
            Children = { _dataStatus, refreshButton }
        };
        Grid.SetColumn(headerActions, 1);
        header.Children.Add(headerActions);
        root.Children.Add(header);

        var content = new Grid
        {
            ColumnSpacing = 18,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1.85, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            }
        };

        var leftColumn = new Grid
        {
            RowSpacing = 16,
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(0.95, GridUnitType.Star) },
                new RowDefinition { Height = new GridLength(1.05, GridUnitType.Star) }
            }
        };
        leftColumn.Children.Add(BuildGraphCard());
        var tableCard = BuildTableCard();
        Grid.SetRow(tableCard, 1);
        leftColumn.Children.Add(tableCard);
        content.Children.Add(leftColumn);

        var todoCard = BuildTodoCard();
        Grid.SetColumn(todoCard, 1);
        content.Children.Add(todoCard);
        Grid.SetRow(content, 1);
        root.Children.Add(content);
        return root;
    }

    private View BuildGraphCard()
    {
        var header = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 10,
            Children =
            {
                new Label { Text = "Graph", FontSize = 21, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center },
                Place(new Label { Text = "Reports For Selected Category", FontSize = 12, TextColor = Color.FromArgb("#64748B"), VerticalOptions = LayoutOptions.Center }, 1, 0),
                Place(_graphAxesLabel, 2, 0),
                Place(new Button { Text = "Export PNG", FontSize = 12, Padding = new Thickness(12, 6), Command = new Command(async () => await ExportGraphPngAsync()) }, 3, 0)
            }
        };

        return UiStyle.Card(new Grid
        {
            RowSpacing = 10,
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Star }
            },
            Children =
            {
                header,
                Place(_chartView, 0, 1)
            }
        });
    }

    private View BuildTableCard()
    {
        var addColumnButton = new Button
        {
            Text = "+ Add column",
            FontSize = 13,
            Padding = new Thickness(12, 6),
            HorizontalOptions = LayoutOptions.Start
        };
        addColumnButton.Clicked += async (_, _) => await AddColumnAsync();
        var exportCsvButton = new Button
        {
            Text = "Export CSV",
            FontSize = 12,
            Padding = new Thickness(12, 6)
        };
        exportCsvButton.Clicked += async (_, _) => await ExportTableCsvAsync();

        var tableHeader = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            Children =
            {
                new Label { Text = "Reports table", FontSize = 21, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center },
                Place(new HorizontalStackLayout { Spacing = 8, Children = { exportCsvButton, addColumnButton } }, 1, 0)
            }
        };
        var tableScroll = new ScrollView
        {
            Orientation = ScrollOrientation.Both,
            Content = _tableGrid
        };
        var content = new Grid
        {
            RowSpacing = 8,
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Star }
            },
            Children =
            {
                tableHeader,
                Place(tableScroll, 0, 1)
            }
        };
        return UiStyle.Card(content);
    }

    private View BuildTodoCard()
    {
        var todoScroll = new ScrollView
        {
            VerticalOptions = LayoutOptions.Fill,
            Content = _todoList
        };
        var content = new Grid
        {
            RowSpacing = 10,
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Star }
            },
            Children =
            {
                new Label { Text = "To-Do", FontSize = 23, FontAttributes = FontAttributes.Bold },
                Place(new Label { Text = "Reports awaiting your confirmation", FontSize = 13, TextColor = Color.FromArgb("#64748B") }, 0, 1),
                Place(_todoCount, 0, 2),
                Place(todoScroll, 0, 3)
            }
        };
        return UiStyle.Card(content);
    }

    private static T Place<T>(T view, int column, int row) where T : View
    {
        Grid.SetColumn(view, column);
        Grid.SetRow(view, row);
        return view;
    }

    private async Task LoadAsync()
    {
        if (!_businessLogic.IsAnalyzerAuthenticated)
        {
            _reports.Clear();
            _pendingReports.Clear();
            RenderTable();
            RenderChart();
            RenderTodoList();
            _dataStatus.Text = "Analyzer login is required to load reports.";
            return;
        }

            _dataStatus.Text = "Loading reports…";
        try
        {
            var reports = await _businessLogic.GetAnalyzerReportsAsync();
            _reports.Clear();
            _reports.AddRange(reports);
            _pendingReports.Clear();
            _pendingReports.AddRange(_reports.Where(report => !report.IsConfirmed));
            RenderTable();
            RenderChart();
            RenderTodoList();
            _dataStatus.Text = $"{_reports.Count} report(s) loaded";
        }
        catch (Exception ex)
        {
            _reports.Clear();
            _pendingReports.Clear();
            RenderTable();
            RenderChart();
            RenderTodoList();
            _dataStatus.Text = "Reports could not be loaded.";
            await DisplayAlertAsync("Unable to load reports", $"Please try again in a moment. {ex}", "OK");
        }
    }

    private async Task AddColumnAsync()
    {
        var nextColumn = AvailableColumns.FirstOrDefault(candidate =>
            _selectedColumns.All(selected => selected.Column.Name != candidate.Name));
        if (nextColumn is null)
        {
            await DisplayAlertAsync("All columns shown", "Every available report column is already in the table.", "OK");
            return;
        }

        _selectedColumns.Add(new ColumnSelection(nextColumn));
        RenderTable();
    }

    private void RemoveColumn(ColumnSelection selection)
    {
        if (_selectedColumns.Count <= 1)
            return;

        _selectedColumns.Remove(selection);
        if (_sortColumn == selection)
            _sortColumn = null;
        RenderTable();
    }

    private void RenderTable()
    {
        _tableGrid.Children.Clear();
        _tableGrid.ColumnDefinitions.Clear();
        _tableGrid.RowDefinitions.Clear();

        for (var columnIndex = 0; columnIndex < _selectedColumns.Count; columnIndex++)
            _tableGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(205) });
        _tableGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var columnIndex = 0; columnIndex < _selectedColumns.Count; columnIndex++)
        {
            var selection = _selectedColumns[columnIndex];
            var picker = new Picker
            {
                Title = "Select column",
                FontSize = 12,
                WidthRequest = 135,
                HorizontalOptions = LayoutOptions.Fill
            };
            foreach (var column in AvailableColumns)
                picker.Items.Add(column.Name);
            picker.SelectedIndex = AvailableColumns.ToList().FindIndex(column => column.Name == selection.Column.Name);
            picker.SelectedIndexChanged += (_, _) =>
            {
                if (picker.SelectedIndex < 0)
                    return;
                selection.Column = AvailableColumns[picker.SelectedIndex];
                _sortColumn = selection;
                _sortAscending = true;
                RenderTable();
            };

            var sortButton = new Button
            {
                Text = _sortColumn == selection ? (_sortAscending ? "↑ Ascending" : "↓ Descending") : "↕ Sort",
                FontSize = 11,
                Padding = new Thickness(8, 5),
                MinimumHeightRequest = 34
            };
            sortButton.Clicked += (_, _) =>
            {
                if (_sortColumn == selection)
                    _sortAscending = !_sortAscending;
                else
                {
                    _sortColumn = selection;
                    _sortAscending = true;
                }
                RenderTable();
            };

            var removeButton = new Button
            {
                Text = "×",
                FontSize = 14,
                Padding = new Thickness(6, 4),
                MinimumWidthRequest = 32,
                MinimumHeightRequest = 34,
                IsEnabled = _selectedColumns.Count > 1
            };
            removeButton.Clicked += (_, _) => RemoveColumn(selection);

            var header = new VerticalStackLayout
            {
                Spacing = 5,
                Padding = new Thickness(8),
                BackgroundColor = columnIndex == 0 ? Color.FromArgb("#C9DFF2") : Color.FromArgb("#DCEBFA"),
                Children =
                {
                    new Label { Text = columnIndex == 0 ? "GRAPH CATEGORY" : "TABLE COLUMN", FontSize = 10, FontAttributes = FontAttributes.Bold, TextColor = columnIndex == 0 ? Color.FromArgb("#315F88") : Color.FromArgb("#5C8DB8") },
                    new HorizontalStackLayout { Spacing = 3, Children = { picker, removeButton } },
                    sortButton
                }
            };
            _tableGrid.Children.Add(Place(header, columnIndex, 0));
        }

        var dataRows = GetSortedReports().ToList();
        if (dataRows.Count == 0)
        {
            _tableGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _tableGrid.Children.Add(Place(new Label { Text = "No reports available.", Padding = new Thickness(10), TextColor = Color.FromArgb("#64748B") }, 0, 1));
            RenderChart();
            return;
        }

        for (var rowIndex = 0; rowIndex < dataRows.Count; rowIndex++)
        {
            var row = rowIndex + 1;
            _tableGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (var columnIndex = 0; columnIndex < _selectedColumns.Count; columnIndex++)
            {
                var report = dataRows[rowIndex];
                var column = _selectedColumns[columnIndex].Column;
                var cell = new Border
                {
                    Stroke = columnIndex == 0 ? Color.FromArgb("#A9C9E5") : Color.FromArgb("#E1E7EF"),
                    StrokeThickness = columnIndex == 0 ? 1.5 : 1,
                    BackgroundColor = columnIndex == 0 ? Color.FromArgb(rowIndex % 2 == 0 ? "#F2F8FD" : "#EAF3FB")
                        : rowIndex % 2 == 0 ? Colors.White : Color.FromArgb("#F8FAFD"),
                    Padding = new Thickness(10, 9),
                    Content = new Label
                    {
                        Text = column.DisplayValue(report),
                        FontSize = 12,
                        LineBreakMode = LineBreakMode.TailTruncation
                    }
                };
                _tableGrid.Children.Add(Place(cell, columnIndex, row));
            }
        }
        RenderChart();
    }

    private IEnumerable<AnalyzerReport> GetSortedReports()
    {
        if (_sortColumn is null)
            return _reports;

        var sorted = _reports.OrderBy(report => _sortColumn.Column.SortValue(report), StringComparer.CurrentCultureIgnoreCase);
        return _sortAscending ? sorted : sorted.Reverse();
    }

    private void RenderChart()
    {
        if (_selectedColumns.Count == 0)
        {
            _graphAxesLabel.Text = "Select a table column to count reports by it.";
            _chart.ChartType = "Bar";
            _chart.Labels = Array.Empty<string>();
            _chart.Values = Array.Empty<double>();
            _chart.XNumericValues = Array.Empty<double>();
            _chart.SeriesLabels = Array.Empty<string>();
            _chart.SeriesValues = Array.Empty<double>();
            _chart.HoverDetails = Array.Empty<string[]>();
            _chart.XAxisTitle = "X";
            _chart.YAxisTitle = "Y";
            _chartView.Invalidate();
            return;
        }

        var xColumn = _selectedColumns[0].Column;
        var labels = new List<string>();
        var values = new List<double>();
        var hoverDetails = new List<string[]>();
        var grouped = _reports.GroupBy(report => GetGraphValue(xColumn, report), StringComparer.OrdinalIgnoreCase);
        var orderedGroups = xColumn.Name switch
        {
            "Date" => grouped.OrderBy(group => group.Min(report => report.ReportedAt.ToLocalTime())),
            "Time" => grouped.OrderBy(group => group.Min(report => report.ReportedAt.ToLocalTime().Hour)),
            _ => grouped.OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
        };
        foreach (var group in orderedGroups)
        {
            labels.Add(group.Key);
            var reports = group.ToList();
            values.Add(reports.Count);
            hoverDetails.Add(BuildHoverDetails(reports));
        }

        const string yAxisTitle = "Report Count";
        _graphAxesLabel.Text = $"({xColumn.Name})";
        _chart.ChartType = "Bar";
        _chart.Labels = labels;
        _chart.Values = values;
        _chart.XNumericValues = Array.Empty<double>();
        _chart.SeriesLabels = Array.Empty<string>();
        _chart.SeriesValues = Array.Empty<double>();
        _chart.HoverDetails = hoverDetails;
        _chart.XAxisTitle = xColumn.Name;
        _chart.YAxisTitle = yAxisTitle;
        _chartView.Invalidate();
    }

    private string[] BuildHoverDetails(IReadOnlyList<AnalyzerReport> reports)
    {
        var details = _selectedColumns.Select(selection =>
        {
            var values = reports
                .Select(selection.Column.DisplayValue)
                .Select(value => string.IsNullOrWhiteSpace(value) ? "(None)" : string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var shownValues = values.Take(3).Select(value => value.Length > 42 ? value[..39] + "…" : value).ToList();
            if (values.Count > 3)
                shownValues.Add($"+{values.Count - 3} more");
            return $"{selection.Column.Name}: {string.Join(", ", shownValues)}";
        }).ToList();

        details.Add($"Reports: {reports.Count}");
        return details.ToArray();
    }

    private async Task ExportTableCsvAsync()
    {
        if (_selectedColumns.Count == 0)
        {
            await DisplayAlertAsync("Nothing to export", "Select at least one table column first.", "OK");
            return;
        }

        var csv = new StringBuilder();
        csv.AppendLine(string.Join(",", _selectedColumns.Select(selection => EscapeCsv(selection.Column.Name))));
        foreach (var report in GetSortedReports())
            csv.AppendLine(string.Join(",", _selectedColumns.Select(selection => EscapeCsv(selection.Column.DisplayValue(report)))));

        try
        {
            var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            var csvBytes = utf8WithBom.GetPreamble().Concat(utf8WithBom.GetBytes(csv.ToString())).ToArray();
            await SaveExportAsync(csvBytes, "BirdStrikeReports.csv", "CSV file", "text/csv");
        }
        catch (Exception)
        {
            await DisplayAlertAsync("Unable to export table", "Please try again in a moment.", "OK");
        }
    }

    private async Task ExportGraphPngAsync()
    {
#if WINDOWS
        try
        {
            if (_chartView.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement nativeChart)
                throw new InvalidOperationException("The graph is not ready to export.");

            var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
            await bitmap.RenderAsync(nativeChart);
            var pixelBuffer = await bitmap.GetPixelsAsync();
            if (bitmap.PixelWidth == 0 || bitmap.PixelHeight == 0)
                throw new InvalidOperationException("The graph has no visible content to export.");

            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(
                Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, stream);
            using var reader = Windows.Storage.Streams.DataReader.FromBuffer(pixelBuffer);
            var pixels = new byte[checked((int)pixelBuffer.Length)];
            reader.ReadBytes(pixels);
            encoder.SetPixelData(
                Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
                Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
                (uint)bitmap.PixelWidth,
                (uint)bitmap.PixelHeight,
                96,
                96,
                pixels);
            await encoder.FlushAsync();

            stream.Seek(0);
            using var pngReader = new Windows.Storage.Streams.DataReader(stream);
            await pngReader.LoadAsync(checked((uint)stream.Size));
            var png = new byte[checked((int)stream.Size)];
            pngReader.ReadBytes(png);
            await SaveExportAsync(png, "BirdStrikeGraph.png", "PNG image", "image/png");
        }
        catch (Exception)
        {
            await DisplayAlertAsync("Unable to export graph", "Please try again in a moment.", "OK");
        }
#else
        await DisplayAlertAsync("Graph export unavailable", "PNG graph export is available in the Windows desktop app.", "OK");
#endif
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
        picker.FileTypeChoices.Add(fileType, new List<string> { Path.GetExtension(fileName) });
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(nativeWindow));
        var file = await picker.PickSaveFileAsync();
        if (file is null)
            return false;

        await Windows.Storage.FileIO.WriteBytesAsync(file, contents);
        await DisplayAlertAsync("Export complete", $"Saved {file.Name}.", "OK");
#else
        var path = Path.Combine(FileSystem.CacheDirectory, uniqueFileName);
        await File.WriteAllBytesAsync(path, contents);
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = $"Export {uniqueFileName}",
            File = new ShareFile(path, contentType)
        });
#endif
        return true;
    }

    private static string EscapeCsv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";

    private static string FormatDoor(AnalyzerReport report)
    {
        var building = string.IsNullOrWhiteSpace(report.Building) ? "(No building)" : report.Building.Trim();
        var door = string.IsNullOrWhiteSpace(report.Door) ? "(No door)" : report.Door.Trim();
        return $"{building} — {door}";
    }

    private static string GetGraphValue(AnalyzerColumn column, AnalyzerReport report)
    {
        var localTime = report.ReportedAt.ToLocalTime();
        if (column.Name == "Date")
            return localTime.ToString("MMM d, yyyy", CultureInfo.CurrentCulture);

        if (column.Name == "Time")
        {
            var startHour = localTime.Hour / 6 * 6;
            var endHour = (startHour + 6) % 24;
            var start = DateTime.Today.AddHours(startHour).ToString("h tt", CultureInfo.CurrentCulture);
            var end = DateTime.Today.AddHours(endHour).ToString("h tt", CultureInfo.CurrentCulture);
            return $"{start}–{end}";
        }

        return column.DisplayValue(report);
    }

    private void RenderTodoList()
    {
        _todoList.Children.Clear();
        _todoCount.Text = $"{_pendingReports.Count} report(s) need review";
        if (_pendingReports.Count == 0)
        {
            _todoList.Children.Add(new Label { Text = "All reports are confirmed.", TextColor = Color.FromArgb("#64748B") });
            return;
        }

        foreach (var report in _pendingReports.ToList())
        {
            var card = UiStyle.Card(new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    new Label { Text = FormatDoor(report), FontSize = 15, FontAttributes = FontAttributes.Bold },
                    new Label { Text = report.Reporter, FontSize = 13 },
                    new Label { Text = report.ReportedAt.ToLocalTime().ToString("MMM d, yyyy  h:mm tt"), FontSize = 12, TextColor = Color.FromArgb("#64748B") },
                    new Label { Text = "Select to review report", FontSize = 12, TextColor = Color.FromArgb("#5C8DB8") }
                }
            });
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await ShowReportPopupAsync(report);
            card.GestureRecognizers.Add(tap);
            _todoList.Children.Add(card);
        }
    }

    private async Task ShowReportPopupAsync(AnalyzerReport report)
    {
        System.Diagnostics.Debug.WriteLine($"Opening report {report.Id}: {report.PhotoUrls.Count} photo URL(s) found.");
        var photoStack = ReportPhotoGallery.Create(report.PhotoUrls, Color.FromArgb("#64748B"));

        var confirmButton = new Button
        {
            Text = "Confirm report",
            BackgroundColor = Color.FromArgb("#85B5DF"),
            TextColor = Color.FromArgb("#101820"),
            FontAttributes = FontAttributes.Bold
        };
        var closeButton = new Button { Text = "Close", BackgroundColor = Colors.Transparent, TextColor = Color.FromArgb("#475467") };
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
                        MaximumWidthRequest = 620,
                        Content = new VerticalStackLayout
                        {
                            Spacing = 12,
                            Children =
                            {
                                new Label { Text = "Report awaiting confirmation", FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#101820") },
                                new Label { Text = $"Reporter: {report.Reporter}", FontSize = 15, TextColor = Color.FromArgb("#101820") },
                                new Label { Text = $"Date: {report.ReportedAt.ToLocalTime():MMM d, yyyy}", FontSize = 14 },
                                new Label { Text = $"Time: {report.ReportedAt.ToLocalTime():h:mm tt}", FontSize = 14 },
                                new Label { Text = $"Location: {FormatDoor(report)}", FontSize = 14 },
                                new Label { Text = string.IsNullOrWhiteSpace(report.Notes) ? "Reporter notes: None" : $"Reporter notes: {report.Notes}", FontSize = 14 },
                                new ScrollView { Content = photoStack, HeightRequest = 280 },
                                confirmButton,
                                closeButton
                            }
                        }
                    }
                }
            }
        };
        closeButton.Clicked += async (_, _) => await Navigation.PopModalAsync();
        confirmButton.Clicked += async (_, _) =>
        {
            confirmButton.IsEnabled = false;
            confirmButton.Text = "Confirming…";
            try
            {
                await _businessLogic.ConfirmReportAsync(report.Id);
                await Navigation.PopModalAsync();
                await LoadAsync();
            }
            catch (Exception ex)
            {
                confirmButton.IsEnabled = true;
                confirmButton.Text = "Confirm report";
                await DisplayAlertAsync("Unable to confirm report", $"Please try again in a moment. {ex}", "OK");
            }
        };
        await Navigation.PushModalAsync(popupPage);
    }

    private async Task ConfirmAsync(AnalyzerReport report)
    {
        try
        {
            await _businessLogic.ConfirmReportAsync(report.Id);
            report.IsConfirmed = true;
            _pendingReports.Remove(report);
            RenderTable();
            RenderChart();
            RenderTodoList();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to confirm report", $"Please try again in a moment. {ex}", "OK");
        }
    }

    private sealed class ColumnSelection(AnalyzerColumn column)
    {
        public AnalyzerColumn Column { get; set; } = column;
    }

    private sealed record AnalyzerColumn(string Name, Func<AnalyzerReport, string> DisplayValue, Func<AnalyzerReport, string> SortValue, Func<AnalyzerReport, double?>? NumericValue = null);
}

/// <summary>Adapter boundary for connecting this page to the app's business/database layers.</summary>
public interface IAnalyzerDataSource
{
    Task<IReadOnlyList<AnalyzerReport>> GetReportsAsync(CancellationToken cancellationToken = default);
    Task ConfirmReportAsync(Guid reportId, CancellationToken cancellationToken = default);
}

/// <summary>In-memory sample source so the page works before a Supabase adapter is added.</summary>
public sealed class SampleAnalyzerDataSource : IAnalyzerDataSource
{
    private readonly List<AnalyzerReport> _reports = new()
    {
        new() { Id = Guid.Parse("a5ecfcbf-758a-4d60-a63f-cf8be36f0844"), Reporter = "James Anderson", Building = "Halsey Science Center", Door = "Door 2", ReportedAt = DateTimeOffset.Now.AddDays(-2).AddHours(-1), IsConfirmed = false },
        new() { Id = Guid.Parse("1c5c3c0b-ae1b-4660-a4fe-ace837633879"), Reporter = "Bob Hawk", Building = "Reeve Memorial Union", Door = "Door 7", ReportedAt = DateTimeOffset.Now.AddDays(-5), IsConfirmed = false },
        new() { Id = Guid.Parse("ab23b65d-fef2-4d13-8b9e-117773759842"), Reporter = "Howard Smith", Building = "Student Recreation and Wellness Center", Door = "Door 1", ReportedAt = DateTimeOffset.Now.AddDays(-12).AddHours(3), IsConfirmed = false },
        new() { Id = Guid.Parse("8dc5bab7-e9d1-46b8-a522-e638db62c66a"), Reporter = "Jen Thomas", Building = "Swart Hall", Door = "Door 4", ReportedAt = DateTimeOffset.Now.AddDays(-20).AddHours(-4), IsConfirmed = true },
        new() { Id = Guid.Parse("8ae55e61-8e06-477a-9a1f-e276144421a3"), Reporter = "Leonard Williams", Building = "Pollock Library", Door = "North Entrance", ReportedAt = DateTimeOffset.Now.AddDays(-35).AddHours(2), IsConfirmed = true }
    };

    public Task<IReadOnlyList<AnalyzerReport>> GetReportsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AnalyzerReport>>(_reports.ToList());

    public Task ConfirmReportAsync(Guid reportId, CancellationToken cancellationToken = default)
    {
        var report = _reports.SingleOrDefault(item => item.Id == reportId)
            ?? throw new KeyNotFoundException("The birdstrike report could not be found.");
        report.IsConfirmed = true;
        return Task.CompletedTask;
    }
}

/// <summary>UI-neutral report DTO mapped from the report model in the data source.</summary>
public sealed class AnalyzerReport
{
    public Guid Id { get; init; }
    public string Reporter { get; init; } = string.Empty;
    public string Building { get; init; } = string.Empty;
    public string Door { get; init; } = string.Empty;
    public DateTimeOffset ReportedAt { get; init; }
    public string ReportDateText { get; init; } = string.Empty;
    public string ReportTimeText { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public IReadOnlyList<string> PhotoUrls { get; init; } = Array.Empty<string>();
    public bool IsConfirmed { get; set; }
}

internal sealed class AnalyzerChartDrawable : IDrawable
{
    public string ChartType { get; set; } = "Bar";
    public IReadOnlyList<string> Labels { get; set; } = Array.Empty<string>();
    public IReadOnlyList<double> Values { get; set; } = Array.Empty<double>();
    public IReadOnlyList<double> XNumericValues { get; set; } = Array.Empty<double>();
    public IReadOnlyList<string> SeriesLabels { get; set; } = Array.Empty<string>();
    public IReadOnlyList<double> SeriesValues { get; set; } = Array.Empty<double>();
    public IReadOnlyList<string[]> HoverDetails { get; set; } = Array.Empty<string[]>();
    public PointF? HoverPosition { get; set; }
    public string XAxisTitle { get; set; } = "X";
    public string YAxisTitle { get; set; } = "Y";

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.SaveState();
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(dirtyRect);

        const float left = 52;
        const float top = 50;
        const float bottom = 58;
        const float right = 16;
        var plot = new RectF(left, top,
            Math.Max(1, dirtyRect.Width - left - right),
            Math.Max(1, dirtyRect.Height - top - bottom));

        canvas.FontSize = 9;
        canvas.FontColor = Color.FromArgb("#64748B");
        canvas.DrawString(YAxisTitle, new RectF(4, 4, dirtyRect.Width - 8, 18), HorizontalAlignment.Left, VerticalAlignment.Center);

        if (Values.Count == 0 || Labels.Count == 0)
        {
            canvas.FontSize = 13;
            canvas.DrawString("Select two table columns to plot X and Y data", plot,
                HorizontalAlignment.Center, VerticalAlignment.Center);
            canvas.RestoreState();
            return;
        }

        var groupedBars = ChartType == "Bar" && SeriesLabels.Count > 0 && SeriesValues.Count == Labels.Count * SeriesLabels.Count;
        var plottedValues = groupedBars ? SeriesValues : Values;
        var minimumY = Math.Min(0, plottedValues.Min());
        var maximumY = Math.Max(1, plottedValues.Max());
        var yRange = Math.Max(1e-9, maximumY - minimumY);
        for (var tick = 0; tick <= 4; tick++)
        {
            var value = minimumY + yRange * tick / 4d;
            var y = plot.Bottom - (float)(tick / 4d * plot.Height);
            canvas.StrokeColor = Color.FromArgb("#E8EDF3");
            canvas.StrokeSize = 1;
            canvas.DrawLine(plot.Left, y, plot.Right, y);
            canvas.FontSize = 9;
            canvas.FontColor = Color.FromArgb("#64748B");
            canvas.DrawString(value.ToString("0.##", CultureInfo.CurrentCulture),
                new RectF(2, y - 8, left - 8, 16), HorizontalAlignment.Right, VerticalAlignment.Center);
        }

        canvas.StrokeColor = Color.FromArgb("#8793A3");
        canvas.StrokeSize = 1;
        canvas.DrawLine(plot.Left, plot.Top, plot.Left, plot.Bottom);
        canvas.DrawLine(plot.Left, plot.Bottom, plot.Right, plot.Bottom);

        string? hoverText = null;
        PointF? hoverPoint = null;
        if (groupedBars)
        {
            var palette = new[] { "#356FC0", "#15977B", "#E18A38", "#7C62B8", "#D45D78", "#148BA6" };
            var legendX = left;
            for (var series = 0; series < SeriesLabels.Count; series++)
            {
                var color = Color.FromArgb(palette[series % palette.Length]);
                canvas.FillColor = color;
                canvas.FillRectangle(legendX, 27, 8, 8);
                canvas.FontSize = 9;
                canvas.FontColor = Color.FromArgb("#475467");
                var legendWidth = Math.Min(110, Math.Max(50, (plot.Width - 12) / Math.Min(SeriesLabels.Count, 5)));
                var legendText = SeriesLabels[series];
                var maxLegendChars = Math.Max(6, (int)(legendWidth / 5));
                if (legendText.Length > maxLegendChars)
                    legendText = legendText[..(maxLegendChars - 1)] + "…";
                canvas.DrawString(legendText, new RectF(legendX + 11, 23, legendWidth, 16), HorizontalAlignment.Left, VerticalAlignment.Center);
                legendX += legendWidth + 28;
                if (legendX > plot.Right - 70)
                    break;
            }

            var categorySlot = plot.Width / Math.Max(1, Labels.Count);
            var barWidth = Math.Max(2, Math.Min(36, categorySlot / Math.Max(1, SeriesLabels.Count) * 0.72f));
            for (var category = 0; category < Labels.Count; category++)
            {
                var center = plot.Left + categorySlot * (category + 0.5f);
                for (var series = 0; series < SeriesLabels.Count; series++)
                {
                    var value = SeriesValues[category * SeriesLabels.Count + series];
                    var height = (float)(value / yRange) * plot.Height;
                    var x = center - categorySlot / 2 + categorySlot * series / SeriesLabels.Count + (categorySlot / SeriesLabels.Count - barWidth) / 2;
                    canvas.FillColor = Color.FromArgb(palette[series % palette.Length]);
                    canvas.FillRectangle(x, plot.Bottom - height, barWidth, Math.Max(1, height));
                    if (value > 0 && HoverPosition is { } pointer && pointer.X >= x && pointer.X <= x + barWidth && pointer.Y >= plot.Bottom - height && pointer.Y <= plot.Bottom)
                    {
                        hoverText = $"{XAxisTitle}: {Labels[category]}\n{SeriesLabels[series]}: {value:0.##}";
                        hoverPoint = pointer;
                    }
                }
            }
        }

        var hasNumericX = XNumericValues.Count == Values.Count;
        var minimumX = hasNumericX ? XNumericValues.Min() : 0;
        var maximumX = hasNumericX ? XNumericValues.Max() : 0;
        var xRange = maximumX - minimumX;
        var slotWidth = plot.Width / Math.Max(1, Values.Count);
        var points = new List<PointF>(Values.Count);
        for (var index = 0; index < Values.Count; index++)
        {
            var x = hasNumericX
                ? (xRange == 0 ? plot.Left + plot.Width / 2 : plot.Left + (float)((XNumericValues[index] - minimumX) / xRange) * plot.Width)
                : plot.Left + slotWidth * (index + 0.5f);
            var normalizedY = (Values[index] - minimumY) / yRange;
            var y = plot.Bottom - (float)normalizedY * plot.Height;
            points.Add(new PointF(x, y));
        }

        if (ChartType == "Bar" && !groupedBars)
        {
            for (var index = 0; index < points.Count; index++)
            {
                var barWidth = Math.Max(2, Math.Min(38, slotWidth * 0.62f));
                var zeroY = plot.Bottom - (float)((0 - minimumY) / yRange) * plot.Height;
                var barTop = Math.Min(points[index].Y, zeroY);
                var barHeight = Math.Max(2, Math.Abs(zeroY - points[index].Y));
                var barLeft = points[index].X - barWidth / 2;
                canvas.FillColor = Color.FromArgb("#356FC0");
                canvas.FillRectangle(barLeft, barTop, barWidth, barHeight);
                if (HoverPosition is { } pointer && pointer.X >= barLeft && pointer.X <= barLeft + barWidth && pointer.Y >= barTop && pointer.Y <= barTop + barHeight)
                {
                    hoverText = index < HoverDetails.Count
                        ? string.Join("\n", HoverDetails[index])
                        : $"{XAxisTitle}: {Labels[index]}\n{YAxisTitle}: {Values[index]:0.##}";
                    hoverPoint = pointer;
                }
            }
        }
        else if (!groupedBars)
        {
            if (ChartType == "Line" && points.Count > 1)
            {
                canvas.StrokeColor = Color.FromArgb("#5C8DB8");
                canvas.StrokeSize = 3;
                for (var index = 1; index < points.Count; index++)
                    canvas.DrawLine(points[index - 1].X, points[index - 1].Y, points[index].X, points[index].Y);
            }

            canvas.FillColor = Color.FromArgb("#5C8DB8");
            foreach (var point in points)
                canvas.FillCircle(point.X, point.Y, ChartType == "Scatter" ? 4 : 3);
        }

        var labelStep = Math.Max(1, (int)Math.Ceiling(Labels.Count / 8d));
        for (var index = 0; index < Labels.Count; index += labelStep)
        {
            var x = groupedBars
                ? plot.Left + plot.Width / Math.Max(1, Labels.Count) * (index + 0.5f)
                : points[index].X;
            var labelSlotWidth = groupedBars ? plot.Width / Math.Max(1, Labels.Count) : slotWidth;
            var labelWidth = Math.Max(34, Math.Min(110, labelSlotWidth * labelStep));
            var rect = new RectF(x - labelWidth / 2, plot.Bottom + 5, labelWidth, 24);
            canvas.FontColor = Color.FromArgb("#475467");
            canvas.FontSize = 9;
            canvas.DrawString(Labels[index], rect, HorizontalAlignment.Center, VerticalAlignment.Top);
        }

        canvas.FontColor = Color.FromArgb("#475467");
        canvas.FontSize = 10;
        canvas.DrawString(XAxisTitle, new RectF(left, dirtyRect.Height - 20, plot.Width, 16),
            HorizontalAlignment.Center, VerticalAlignment.Center);
        if (hoverText is not null && hoverPoint is { } pointerPosition)
        {
            const float tooltipWidth = 280;
            var tooltipLineCount = hoverText.Count(character => character == '\n') + 1;
            var tooltipHeight = Math.Min(dirtyRect.Height - 8, Math.Max(48, tooltipLineCount * 17 + 12));
            var tooltipX = Math.Clamp(pointerPosition.X + 12, 4, Math.Max(4, dirtyRect.Width - tooltipWidth - 4));
            var tooltipY = Math.Clamp(pointerPosition.Y - tooltipHeight - 8, 4, Math.Max(4, dirtyRect.Height - tooltipHeight - 4));
            canvas.FillColor = Colors.White;
            canvas.FillRectangle(tooltipX, tooltipY, tooltipWidth, tooltipHeight);
            canvas.StrokeColor = Color.FromArgb("#8A9AAF");
            canvas.StrokeSize = 1;
            canvas.DrawRectangle(tooltipX, tooltipY, tooltipWidth, tooltipHeight);
            canvas.FontColor = Color.FromArgb("#172B3D");
            canvas.FontSize = 10;
            canvas.DrawString(hoverText, new RectF(tooltipX + 7, tooltipY + 5, tooltipWidth - 14, tooltipHeight - 10), HorizontalAlignment.Left, VerticalAlignment.Top);
        }
        canvas.RestoreState();
    }
}
