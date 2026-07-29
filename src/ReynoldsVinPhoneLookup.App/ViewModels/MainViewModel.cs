using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using ReynoldsVinPhoneLookup.App.Services;
using ReynoldsVinPhoneLookup.Core.Automation;
using ReynoldsVinPhoneLookup.Core.Excel;
using ReynoldsVinPhoneLookup.Core.Mock;
using ReynoldsVinPhoneLookup.Core.Phone;
using ReynoldsVinPhoneLookup.Core.Workflow;
using ReynoldsVinPhoneLookup.Windows;

namespace ReynoldsVinPhoneLookup.App.ViewModels;

/// <summary>
/// Backs the main dashboard window. Owns the workbook/driver/batch-runner lifecycle for a run
/// and mirrors its progress into bindable properties. "Use Mock Reynolds" lets the whole
/// application — GUI included, not just the automated test suite — be exercised end-to-end
/// without real Reynolds access.
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _elapsedTimer;
    private readonly Stopwatch _elapsedStopwatch = new();

    // Captured on the UI thread (this constructor always runs there); background-thread
    // continuations (Core awaits use ConfigureAwait(false)) must marshal back through this
    // rather than querying Dispatcher.CurrentDispatcher, which would just return/create a
    // dispatcher for whichever thread happens to be calling it.
    private readonly Dispatcher _uiDispatcher = Dispatcher.CurrentDispatcher;

    private ExcelWorkbookService? _workbook;
    private BatchRunner? _runner;
    private CancellationTokenSource? _runCts;

    public MainViewModel()
    {
        _settings = AppSettings.Load(App.SettingsPath);
        ExcelPath = _settings.LastSpreadsheetPath;
        CalibrationProfile = File.Exists(App.CalibrationPath) ? CalibrationProfile.Load(App.CalibrationPath) : new CalibrationProfile();

        SelectExcelCommand = new RelayCommand(SelectExcel);
        CalibrateCommand = new RelayCommand(OpenCalibrationWizard);
        InspectUiCommand = new RelayCommand(OpenInspector, () => !UseMockReynolds);
        StartCommand = new AsyncRelayCommand(StartAsync, () => !IsRunning && CanStart());
        PauseCommand = new RelayCommand(() => _runner?.Control.Pause(), () => IsRunning && !IsPaused);
        ResumeCommand = new RelayCommand(() => _runner?.Control.Resume(), () => IsRunning && IsPaused);
        StopCommand = new RelayCommand(() => _runner?.Control.Stop(), () => IsRunning);
        TestCurrentVinCommand = new AsyncRelayCommand(TestCurrentVinAsync, () => !IsRunning && CanStart());

        _elapsedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _elapsedTimer.Tick += (_, _) => ElapsedTimeText = _elapsedStopwatch.Elapsed.ToString(@"hh\:mm\:ss");
    }

    public ObservableCollection<string> ActivityLog { get; } = new();

    public CalibrationProfile CalibrationProfile { get; private set; }

    private string? _excelPath;
    public string? ExcelPath
    {
        get => _excelPath;
        set => SetField(ref _excelPath, value);
    }

    private bool _useMockReynolds = true;
    public bool UseMockReynolds
    {
        get => _useMockReynolds;
        set
        {
            if (SetField(ref _useMockReynolds, value))
            {
                (InspectUiCommand as RelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    private int _currentRow;
    public int CurrentRow { get => _currentRow; set => SetField(ref _currentRow, value); }

    private string _currentVin = string.Empty;
    public string CurrentVin { get => _currentVin; set => SetField(ref _currentVin, value); }

    private string _phoneDetected = string.Empty;
    public string PhoneDetected { get => _phoneDetected; set => SetField(ref _phoneDetected, value); }

    private string _statusText = "Idle";
    public string StatusText { get => _statusText; set => SetField(ref _statusText, value); }

    private int _processedCount;
    public int ProcessedCount { get => _processedCount; set => SetField(ref _processedCount, value); }

    private int _phoneFoundCount;
    public int PhoneFoundCount { get => _phoneFoundCount; set => SetField(ref _phoneFoundCount, value); }

    private int _noPhoneCount;
    public int NoPhoneCount { get => _noPhoneCount; set => SetField(ref _noPhoneCount, value); }

    private int _errorCount;
    public int ErrorCount { get => _errorCount; set => SetField(ref _errorCount, value); }

    private string _elapsedTimeText = "00:00:00";
    public string ElapsedTimeText { get => _elapsedTimeText; set => SetField(ref _elapsedTimeText, value); }

    private bool _isRunning;
    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (SetField(ref _isRunning, value))
            {
                RaiseAllCanExecuteChanged();
            }
        }
    }

    private bool _isPaused;
    public bool IsPaused
    {
        get => _isPaused;
        set
        {
            if (SetField(ref _isPaused, value))
            {
                RaiseAllCanExecuteChanged();
            }
        }
    }

    private int _testRowNumber = 2;
    public int TestRowNumber { get => _testRowNumber; set => SetField(ref _testRowNumber, value); }

    public RelayCommand SelectExcelCommand { get; }
    public RelayCommand CalibrateCommand { get; }
    public RelayCommand InspectUiCommand { get; }
    public AsyncRelayCommand StartCommand { get; }
    public RelayCommand PauseCommand { get; }
    public RelayCommand ResumeCommand { get; }
    public RelayCommand StopCommand { get; }
    public AsyncRelayCommand TestCurrentVinCommand { get; }

    private bool CanStart() => !string.IsNullOrWhiteSpace(ExcelPath) && File.Exists(ExcelPath) && (UseMockReynolds || CalibrationProfile.IsComplete);

    private void SelectExcel()
    {
        var dialog = new OpenFileDialog { Filter = "Excel Workbook (*.xlsx)|*.xlsx", Title = "Select VIN Spreadsheet" };
        if (dialog.ShowDialog() == true)
        {
            ExcelPath = dialog.FileName;
            _settings.LastSpreadsheetPath = ExcelPath;
            _settings.Save(App.SettingsPath);
            StartCommand.RaiseCanExecuteChanged();
            TestCurrentVinCommand.RaiseCanExecuteChanged();
        }
    }

    private void OpenCalibrationWizard()
    {
        var wizard = new Views.CalibrationWizardWindow(CalibrationProfile, ExcelPath);
        if (wizard.ShowDialog() == true)
        {
            CalibrationProfile = wizard.ResultProfile;
            CalibrationProfile.CalibratedAtUtc = DateTime.UtcNow;
            CalibrationProfile.Save(App.CalibrationPath);
            Log($"Calibration saved to {App.CalibrationPath}");
            StartCommand.RaiseCanExecuteChanged();
            TestCurrentVinCommand.RaiseCanExecuteChanged();
        }
    }

    private void OpenInspector()
    {
        var window = new Views.InspectorWindow();
        window.Show();
    }

    private async Task StartAsync() => await RunAsync(onlyRowNumbers: null);

    private async Task TestCurrentVinAsync() => await RunAsync(onlyRowNumbers: new HashSet<int> { TestRowNumber });

    private async Task RunAsync(IReadOnlySet<int>? onlyRowNumbers)
    {
        IReynoldsDriver? driver = null;

        try
        {
            IsRunning = true;
            IsPaused = false;
            _elapsedStopwatch.Restart();
            _elapsedTimer.Start();
            StatusText = "Starting...";

            _workbook?.Dispose();
            _workbook = ExcelWorkbookService.Open(ExcelPath!);

            // WindowsReynoldsDriver takes ownership of the UIA reader and OCR engine and
            // disposes them itself; they are not separately `using`'d here to avoid a double-dispose.
            driver = UseMockReynolds
                ? new MockReynoldsDriver(DemoCustomers.Sample)
                : new WindowsReynoldsDriver(CalibrationProfile, new UiAutomationReader(), new OcrEngine(Path.Combine(AppContext.BaseDirectory, "tessdata")));

            var options = new VinProcessingOptions
            {
                WaitForResultTimeout = TimeSpan.FromSeconds(CalibrationProfile.WaitTimeoutSeconds),
                MaxOcrAttempts = CalibrationProfile.MaxOcrAttempts,
            };

            var logger = App.CreateRunLogger();
            _runner = new BatchRunner(_workbook, driver, options, logger);
            _runner.StateChanged += state => _uiDispatcher.Invoke(() => StatusText = state.ToString());
            _runner.RowSkipped += row => _uiDispatcher.Invoke(() => Log($"Row {row.RowNumber} ({row.RawVin}): already complete, skipped."));
            _runner.RowProcessed += (row, result) => _uiDispatcher.Invoke(() =>
            {
                CurrentRow = row.RowNumber;
                CurrentVin = result.Vin;
                PhoneDetected = result.PhoneDigits ?? string.Empty;
                ProcessedCount++;
                switch (result.Status)
                {
                    case LookupStatus.Found: PhoneFoundCount++; break;
                    case LookupStatus.NoPhone: NoPhoneCount++; break;
                    case LookupStatus.LookupError:
                    case LookupStatus.OcrUncertain:
                    case LookupStatus.InvalidVin:
                        ErrorCount++;
                        break;
                }

                Log($"Row {row.RowNumber} ({result.Vin}): {result.Status.ToCellText()} — {result.Message}");
            });

            _runCts = new CancellationTokenSource();
            var summary = await _runner.RunAsync(_runCts.Token, onlyRowNumbers);

            StatusText = "Complete";
            Log($"Done. Total {summary.TotalRows}, found {summary.PhoneFound}, no phone {summary.NoPhoneFound}, " +
                $"invalid VIN {summary.InvalidVin}, OCR uncertain {summary.OcrUncertain}, errors {summary.LookupErrors}, " +
                $"skipped {summary.SkippedAlreadyComplete}, elapsed {summary.Elapsed:hh\\:mm\\:ss}.");
        }
        catch (Exception ex)
        {
            StatusText = "Error";
            Log($"Run failed: {ex.Message}");
        }
        finally
        {
            IsRunning = false;
            IsPaused = false;
            _elapsedTimer.Stop();
            (driver as IDisposable)?.Dispose();
            _workbook?.Dispose();
            _workbook = null;
        }
    }

    private void Log(string message) => ActivityLog.Insert(0, $"{DateTime.Now:HH:mm:ss}  {message}");

    private void RaiseAllCanExecuteChanged()
    {
        StartCommand.RaiseCanExecuteChanged();
        PauseCommand.RaiseCanExecuteChanged();
        ResumeCommand.RaiseCanExecuteChanged();
        StopCommand.RaiseCanExecuteChanged();
        TestCurrentVinCommand.RaiseCanExecuteChanged();
    }
}
