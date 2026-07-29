namespace ReynoldsVinPhoneLookup.Core.Logging;

/// <summary>
/// One structured audit-log entry for a single VIN lookup attempt. Never includes screenshots
/// or raw OCR images — text only.
/// </summary>
public sealed record LogEvent(
    DateTime TimestampUtc,
    int RowNumber,
    string Vin,
    string Stage,
    string? PhoneType,
    string? PhoneResult,
    double? Confidence,
    string Status,
    string? Message,
    long? DurationMs);
