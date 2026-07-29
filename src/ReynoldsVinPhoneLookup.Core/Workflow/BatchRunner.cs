using System.Diagnostics;
using ReynoldsVinPhoneLookup.Core.Automation;
using ReynoldsVinPhoneLookup.Core.Excel;
using ReynoldsVinPhoneLookup.Core.Logging;

namespace ReynoldsVinPhoneLookup.Core.Workflow;

/// <summary>
/// Loops over every incomplete row in the workbook, running each one through
/// <see cref="VinProcessor"/>, saving the workbook after every row, and honoring
/// pause/resume/stop via <see cref="Control"/>. This is what both the full-batch Start button
/// and the single-row Test Current VIN button run (the latter just supplies a one-row subset).
/// </summary>
public sealed class BatchRunner
{
    private readonly ExcelWorkbookService _workbook;
    private readonly IReynoldsDriver _driver;
    private readonly VinProcessingOptions _options;
    private readonly IRunLogger _logger;

    public RunControl Control { get; } = new();

    public event Action<RowRecord, ProcessingResult>? RowProcessed;
    public event Action<RowRecord>? RowSkipped;
    public event Action<ProcessingState>? StateChanged;

    public BatchRunner(ExcelWorkbookService workbook, IReynoldsDriver driver, VinProcessingOptions options, IRunLogger logger)
    {
        _workbook = workbook;
        _driver = driver;
        _options = options;
        _logger = logger;
    }

    /// <summary>
    /// Runs every incomplete row, or (when <paramref name="onlyRowNumbers"/> is supplied) only
    /// those specific rows — used by Test Current VIN / small-batch validation runs.
    /// </summary>
    public async Task<BatchSummary> RunAsync(CancellationToken cancellationToken, IReadOnlySet<int>? onlyRowNumbers = null)
    {
        var summary = new BatchSummary();
        var stopwatch = Stopwatch.StartNew();

        var rows = _workbook.GetRows();
        if (onlyRowNumbers is not null)
        {
            rows = rows.Where(r => onlyRowNumbers.Contains(r.RowNumber)).ToList();
        }

        summary.TotalRows = rows.Count;

        var processor = new VinProcessor(_driver, _options, _logger);
        processor.StateChanged += state => StateChanged?.Invoke(state);

        foreach (var row in rows)
        {
            if (Control.IsStopRequested || cancellationToken.IsCancellationRequested)
            {
                break;
            }

            await Control.WaitIfPausedAsync(cancellationToken).ConfigureAwait(false);

            if (Control.IsStopRequested)
            {
                break;
            }

            if (onlyRowNumbers is null && row.IsComplete())
            {
                summary.SkippedAlreadyComplete++;
                RowSkipped?.Invoke(row);
                continue;
            }

            var result = await processor.ProcessRowAsync(row, cancellationToken).ConfigureAwait(false);

            StateChanged?.Invoke(ProcessingState.WritingExcel);
            _workbook.SetResult(result.RowNumber, result.PhoneDigits, result.Status, DateTime.UtcNow);
            _workbook.Save();

            Tally(summary, result.Status);
            RowProcessed?.Invoke(row, result);

            StateChanged?.Invoke(ProcessingState.NextRow);
        }

        stopwatch.Stop();
        summary.Elapsed = stopwatch.Elapsed;
        StateChanged?.Invoke(Control.IsStopRequested ? ProcessingState.Idle : ProcessingState.Complete);
        return summary;
    }

    private static void Tally(BatchSummary summary, LookupStatus status)
    {
        switch (status)
        {
            case LookupStatus.Found:
                summary.PhoneFound++;
                break;
            case LookupStatus.NoPhone:
                summary.NoPhoneFound++;
                break;
            case LookupStatus.InvalidVin:
                summary.InvalidVin++;
                break;
            case LookupStatus.OcrUncertain:
                summary.OcrUncertain++;
                break;
            case LookupStatus.LookupError:
                summary.LookupErrors++;
                break;
        }
    }
}
