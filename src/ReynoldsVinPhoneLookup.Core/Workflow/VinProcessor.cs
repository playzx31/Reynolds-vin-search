using System.Diagnostics;
using ReynoldsVinPhoneLookup.Core.Automation;
using ReynoldsVinPhoneLookup.Core.Excel;
using ReynoldsVinPhoneLookup.Core.Logging;
using ReynoldsVinPhoneLookup.Core.Phone;
using ReynoldsVinPhoneLookup.Core.Vin;

namespace ReynoldsVinPhoneLookup.Core.Workflow;

/// <summary>
/// Drives one VIN through the full Reynolds lifecycle (focus -> clear -> enter -> submit ->
/// wait -> read phone -> validate -> return to search), against whichever <see cref="IReynoldsDriver"/>
/// is supplied (mock or real). Never touches Excel directly — the caller (<see cref="BatchRunner"/>)
/// owns writing the result to the workbook so this class stays reusable and easy to unit test.
/// </summary>
public sealed class VinProcessor
{
    private readonly IReynoldsDriver _driver;
    private readonly VinProcessingOptions _options;
    private readonly IRunLogger _logger;

    public event Action<ProcessingState>? StateChanged;

    public VinProcessor(IReynoldsDriver driver, VinProcessingOptions options, IRunLogger logger)
    {
        _driver = driver;
        _options = options;
        _logger = logger;
    }

    public async Task<ProcessingResult> ProcessRowAsync(RowRecord row, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        SetState(ProcessingState.ReadingVin);
        var vin = VinValidator.Normalize(row.RawVin);
        if (!VinValidator.IsValid(vin))
        {
            return Finish(row, vin, LookupStatus.InvalidVin, null, null, null,
                "VIN is not a well-formed 17-character VIN.", stopwatch);
        }

        SetState(ProcessingState.FocusingReynolds);
        if (!await _driver.IsReynoldsForegroundAsync(cancellationToken).ConfigureAwait(false))
        {
            var broughtToFront = await _driver.BringReynoldsToForegroundAsync(cancellationToken).ConfigureAwait(false);
            if (!broughtToFront || !await _driver.IsReynoldsForegroundAsync(cancellationToken).ConfigureAwait(false))
            {
                return Finish(row, vin, LookupStatus.LookupError, null, null, null,
                    "Reynolds window could not be brought to the foreground; skipped for safety.", stopwatch);
            }
        }

        SetState(ProcessingState.EnteringVin);
        await _driver.ClearVinFieldAsync(cancellationToken).ConfigureAwait(false);
        await _driver.EnterVinAsync(vin, cancellationToken).ConfigureAwait(false);
        await _driver.SubmitAsync(cancellationToken).ConfigureAwait(false);

        SetState(ProcessingState.WaitingForResult);
        var waitResult = await _driver.WaitForResultAsync(_options.WaitForResultTimeout, cancellationToken).ConfigureAwait(false);
        if (!waitResult.ResultScreenDetected)
        {
            return Finish(row, vin, LookupStatus.LookupError, null, null, null, waitResult.Reason, stopwatch);
        }

        SetState(ProcessingState.ReadingPhone);
        var scan = PhoneScanResult.Empty;
        for (var attempt = 1; attempt <= _options.MaxOcrAttempts; attempt++)
        {
            scan = await _driver.ReadPhoneRegionAsync(cancellationToken).ConfigureAwait(false);
            if (scan.Candidates.Count > 0)
            {
                break;
            }

            if (attempt < _options.MaxOcrAttempts)
            {
                await Task.Delay(_options.OcrRetryDelay, cancellationToken).ConfigureAwait(false);
            }
        }

        SetState(ProcessingState.ValidatingPhone);
        var best = PhoneSelector.SelectBest(scan.Candidates);

        LookupStatus status;
        string? digits = null;
        PhoneType? phoneType = null;
        double? confidence = null;
        string message;

        if (best is null)
        {
            if (scan.HasUnresolvedLabel)
            {
                status = LookupStatus.OcrUncertain;
                message = "A phone label was found but its value could not be confidently read.";
            }
            else
            {
                status = LookupStatus.NoPhone;
                message = "No phone field was found on the customer screen.";
            }
        }
        else if (best.Value.Confidence < _options.MinAcceptablePhoneConfidence)
        {
            status = LookupStatus.OcrUncertain;
            confidence = best.Value.Confidence;
            message = $"Low-confidence read ({best.Value.Confidence:0}) for a {best.Value.Type} number; left blank rather than guessing.";
        }
        else
        {
            status = LookupStatus.Found;
            digits = best.Value.Digits;
            phoneType = best.Value.Type;
            confidence = best.Value.Confidence;
            message = $"Found {best.Value.Type} phone.";
        }

        SetState(ProcessingState.ReturningToSearch);
        await _driver.ReturnToSearchAsync(cancellationToken).ConfigureAwait(false);

        return Finish(row, vin, status, digits, phoneType, confidence, message, stopwatch);
    }

    private void SetState(ProcessingState state) => StateChanged?.Invoke(state);

    private ProcessingResult Finish(
        RowRecord row, string vin, LookupStatus status, string? digits, PhoneType? phoneType,
        double? confidence, string message, Stopwatch stopwatch)
    {
        stopwatch.Stop();
        _logger.Log(new LogEvent(
            DateTime.UtcNow,
            row.RowNumber,
            vin,
            "Complete",
            phoneType?.ToString(),
            digits,
            confidence,
            status.ToCellText(),
            message,
            stopwatch.ElapsedMilliseconds));

        return new ProcessingResult(row.RowNumber, vin, status, digits, phoneType, confidence, message, stopwatch.Elapsed);
    }
}
