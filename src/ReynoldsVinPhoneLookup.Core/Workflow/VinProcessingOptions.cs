namespace ReynoldsVinPhoneLookup.Core.Workflow;

/// <summary>
/// Timeouts and retry limits for processing a single VIN. Populated from the calibration
/// profile (real Reynolds) or sensible fixed defaults (mock/tests).
/// </summary>
public sealed class VinProcessingOptions
{
    public TimeSpan WaitForResultTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Up to this many OCR captures are attempted if the first read finds nothing (per spec: 2-3 total), never unbounded.</summary>
    public int MaxOcrAttempts { get; init; } = 3;

    public TimeSpan OcrRetryDelay { get; init; } = TimeSpan.FromMilliseconds(300);

    /// <summary>Below this confidence (0-100), a found-looking number is treated as OCR UNCERTAIN rather than trusted.</summary>
    public double MinAcceptablePhoneConfidence { get; init; } = 50;
}
