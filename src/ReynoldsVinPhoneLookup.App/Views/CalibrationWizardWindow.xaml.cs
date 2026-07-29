using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using ReynoldsVinPhoneLookup.Core.Automation;
using ReynoldsVinPhoneLookup.Core.Excel;
using ReynoldsVinPhoneLookup.Core.Workflow;
using ReynoldsVinPhoneLookup.Windows;

namespace ReynoldsVinPhoneLookup.App.Views;

/// <summary>
/// Six-page calibration wizard: select the spreadsheet, navigate Reynolds manually, capture the
/// VIN field position, draw the customer-info region, configure the return-to-search action, and
/// run one real test VIN — all producing a <see cref="CalibrationProfile"/> stored with
/// window-relative coordinates so it survives the Reynolds window moving/resizing.
/// </summary>
public partial class CalibrationWizardWindow : Window
{
    private readonly FrameworkElement[] _pages;
    private readonly string[] _pageTitles =
    {
        "Step 1 of 6 — Select spreadsheet",
        "Step 2 of 6 — Navigate Reynolds",
        "Step 3 of 6 — Identify the VIN input field",
        "Step 4 of 6 — Identify the customer-information region",
        "Step 5 of 6 — Return-to-search action",
        "Step 6 of 6 — Run a test VIN",
    };

    private int _pageIndex;
    private string? _excelPath;

    private string? _vinWindowTitle;
    private double _vinFractionX;
    private double _vinFractionY;
    private bool _vinCaptured;

    private double _regionFractionX;
    private double _regionFractionY;
    private double _regionFractionWidth;
    private double _regionFractionHeight;
    private bool _regionCaptured;

    private double _returnClickFractionX;
    private double _returnClickFractionY;
    private bool _returnClickCaptured;

    public CalibrationProfile ResultProfile { get; private set; } = new();

    public CalibrationWizardWindow(CalibrationProfile existing, string? excelPath)
    {
        InitializeComponent();
        _pages = new FrameworkElement[] { Page0, Page1, Page2, Page3, Page4, Page5 };

        _excelPath = excelPath;
        ExcelPathBox.Text = excelPath ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(existing.WindowTitleContains))
        {
            _vinWindowTitle = existing.WindowTitleContains;
        }

        if (existing.VinFieldPosition is { } vinPos)
        {
            _vinFractionX = vinPos.FractionX;
            _vinFractionY = vinPos.FractionY;
            _vinCaptured = true;
            VinCaptureResult.Text = $"Previously captured: window \"{_vinWindowTitle}\" at ({_vinFractionX:P0}, {_vinFractionY:P0}).";
        }

        if (existing.CustomerInfoRegion is { } region)
        {
            _regionFractionX = region.FractionX;
            _regionFractionY = region.FractionY;
            _regionFractionWidth = region.FractionWidth;
            _regionFractionHeight = region.FractionHeight;
            _regionCaptured = true;
            RegionCaptureResult.Text = $"Previously captured region: {_regionFractionWidth:P0} x {_regionFractionHeight:P0} at ({_regionFractionX:P0}, {_regionFractionY:P0}).";
        }

        switch (existing.ReturnToSearch.Type)
        {
            case ReturnToSearchActionType.KeyPress:
                ReturnKeyRadio.IsChecked = true;
                ReturnKeyBox.Text = existing.ReturnToSearch.Key ?? "ESCAPE";
                break;
            case ReturnToSearchActionType.Click when existing.ReturnToSearch.ClickPosition is { } clickPos:
                ReturnClickRadio.IsChecked = true;
                _returnClickFractionX = clickPos.FractionX;
                _returnClickFractionY = clickPos.FractionY;
                _returnClickCaptured = true;
                ReturnClickResult.Text = $"Previously captured: ({_returnClickFractionX:P0}, {_returnClickFractionY:P0}).";
                break;
            default:
                ReturnNoneRadio.IsChecked = true;
                break;
        }

        ShowPage(0);
    }

    private void ShowPage(int index)
    {
        _pageIndex = index;
        for (var i = 0; i < _pages.Length; i++)
        {
            _pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
        }

        PageTitleText.Text = _pageTitles[index];
        BackButton.IsEnabled = index > 0;
        var isLastPage = index == _pages.Length - 1;
        NextButton.Visibility = isLastPage ? Visibility.Collapsed : Visibility.Visible;
        FinishButton.Visibility = isLastPage ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_pageIndex > 0)
        {
            ShowPage(_pageIndex - 1);
        }
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_pageIndex < _pages.Length - 1)
        {
            ShowPage(_pageIndex + 1);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void Finish_Click(object sender, RoutedEventArgs e)
    {
        ResultProfile = BuildProfile();
        DialogResult = true;
    }

    private void BrowseExcel_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Excel Workbook (*.xlsx)|*.xlsx", Title = "Select VIN Spreadsheet" };
        if (dialog.ShowDialog() == true)
        {
            _excelPath = dialog.FileName;
            ExcelPathBox.Text = _excelPath;
        }
    }

    private void CaptureVinField_Click(object sender, RoutedEventArgs e)
    {
        StartCountdown(VinCaptureCountdown, 5, () =>
        {
            var point = CalibrationCapture.GetCursorScreenPosition();
            var captured = CalibrationCapture.GetTopLevelWindowAtCursor();
            if (captured is null || captured.ClientWidth <= 0 || captured.ClientHeight <= 0)
            {
                VinCaptureResult.Text = "Could not detect a window under the cursor. Move the mouse over Reynolds and try again.";
                return;
            }

            _vinWindowTitle = captured.Title;
            _vinFractionX = (double)(point.X - captured.ClientLeft) / captured.ClientWidth;
            _vinFractionY = (double)(point.Y - captured.ClientTop) / captured.ClientHeight;
            _vinCaptured = true;
            VinCaptureResult.Text = $"Captured: window \"{captured.Title}\" at ({_vinFractionX:P0}, {_vinFractionY:P0}) of the window.";
        });
    }

    private void CaptureReturnClick_Click(object sender, RoutedEventArgs e)
    {
        StartCountdown(ReturnClickCountdown, 5, () =>
        {
            var point = CalibrationCapture.GetCursorScreenPosition();
            var captured = CalibrationCapture.GetTopLevelWindowAtCursor();
            if (captured is null || captured.ClientWidth <= 0 || captured.ClientHeight <= 0)
            {
                ReturnClickResult.Text = "Could not detect a window under the cursor. Try again.";
                return;
            }

            _returnClickFractionX = (double)(point.X - captured.ClientLeft) / captured.ClientWidth;
            _returnClickFractionY = (double)(point.Y - captured.ClientTop) / captured.ClientHeight;
            _returnClickCaptured = true;
            ReturnClickResult.Text = $"Captured: ({_returnClickFractionX:P0}, {_returnClickFractionY:P0}) of the window.";
        });
    }

    private void CaptureRegion_Click(object sender, RoutedEventArgs e)
    {
        if (!_vinCaptured || _vinWindowTitle is null)
        {
            RegionCaptureResult.Text = "Capture the VIN field first (previous step) so the region can be measured against the same window.";
            return;
        }

        var overlay = new RegionSelectorOverlay { Owner = this };
        var ok = overlay.ShowDialog();
        if (ok != true || overlay.Result is null)
        {
            RegionCaptureResult.Text = "Region selection cancelled.";
            return;
        }

        var client = CalibrationCapture.GetClientAreaByTitle(_vinWindowTitle);
        if (client is null || client.Value.Width <= 0 || client.Value.Height <= 0)
        {
            RegionCaptureResult.Text = "Could not find the Reynolds window anymore. Bring it back to the foreground and try again.";
            return;
        }

        var (rx, ry, rw, rh) = overlay.Result.Value;
        _regionFractionX = (double)(rx - client.Value.Left) / client.Value.Width;
        _regionFractionY = (double)(ry - client.Value.Top) / client.Value.Height;
        _regionFractionWidth = (double)rw / client.Value.Width;
        _regionFractionHeight = (double)rh / client.Value.Height;
        _regionCaptured = true;
        RegionCaptureResult.Text = $"Captured region: {_regionFractionWidth:P0} x {_regionFractionHeight:P0} of window size, at ({_regionFractionX:P0}, {_regionFractionY:P0}).";
    }

    private static void StartCountdown(TextBlock countdownLabel, int seconds, Action onComplete)
    {
        var remaining = seconds;
        countdownLabel.Text = remaining.ToString();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            remaining--;
            if (remaining <= 0)
            {
                timer.Stop();
                countdownLabel.Text = string.Empty;
                onComplete();
            }
            else
            {
                countdownLabel.Text = remaining.ToString();
            }
        };
        timer.Start();
    }

    private CalibrationProfile BuildProfile()
    {
        return new CalibrationProfile
        {
            WindowTitleContains = _vinWindowTitle ?? string.Empty,
            VinFieldPosition = _vinCaptured ? new RelativePoint(_vinFractionX, _vinFractionY) : null,
            CustomerInfoRegion = _regionCaptured
                ? new RelativeRect(_regionFractionX, _regionFractionY, _regionFractionWidth, _regionFractionHeight)
                : null,
            ReturnToSearch = BuildReturnAction(),
        };
    }

    private ReturnToSearchAction BuildReturnAction()
    {
        if (ReturnKeyRadio.IsChecked == true)
        {
            return ReturnToSearchAction.PressKey(ReturnKeyBox.Text.Trim());
        }

        if (ReturnClickRadio.IsChecked == true && _returnClickCaptured)
        {
            return ReturnToSearchAction.ClickAt(new RelativePoint(_returnClickFractionX, _returnClickFractionY));
        }

        return ReturnToSearchAction.NoActionNeeded();
    }

    private async void RunTestVin_Click(object sender, RoutedEventArgs e)
    {
        TestVinResult.Text = "Running...";

        if (string.IsNullOrWhiteSpace(_excelPath) || !File.Exists(_excelPath))
        {
            TestVinResult.Text = "Select a spreadsheet on step 1 first.";
            return;
        }

        if (!int.TryParse(TestRowBox.Text, out var rowNumber) || rowNumber < 2)
        {
            TestVinResult.Text = "Enter a valid Excel row number (2 or greater).";
            return;
        }

        var profile = BuildProfile();
        if (!profile.IsComplete)
        {
            TestVinResult.Text = "Capture the VIN field and customer-info region first (steps 3-4).";
            return;
        }

        WindowsReynoldsDriver? driver = null;
        ExcelWorkbookService? workbook = null;
        try
        {
            workbook = ExcelWorkbookService.Open(_excelPath);
            driver = new WindowsReynoldsDriver(profile, new UiAutomationReader(), new OcrEngine(Path.Combine(AppContext.BaseDirectory, "tessdata")));

            var options = new VinProcessingOptions
            {
                WaitForResultTimeout = TimeSpan.FromSeconds(profile.WaitTimeoutSeconds),
                MaxOcrAttempts = profile.MaxOcrAttempts,
            };

            var logger = App.CreateRunLogger();
            var runner = new BatchRunner(workbook, driver, options, logger);
            var summary = await runner.RunAsync(CancellationToken.None, new HashSet<int> { rowNumber });

            var row = workbook.GetRows().FirstOrDefault(r => r.RowNumber == rowNumber);
            TestVinResult.Text = row is null
                ? $"Row {rowNumber} has no VIN — nothing to test."
                : $"VIN {row.RawVin}: {row.Status} — Phone: {(string.IsNullOrEmpty(row.Phone) ? "(none)" : row.Phone)}. " +
                  $"({summary.PhoneFound} found, {summary.LookupErrors} errors)";
        }
        catch (Exception ex)
        {
            TestVinResult.Text = $"Test failed: {ex.Message}";
        }
        finally
        {
            driver?.Dispose();
            workbook?.Dispose();
        }
    }
}
