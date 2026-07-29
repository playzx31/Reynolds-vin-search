namespace ReynoldsVinPhoneLookup.Core.Excel;

/// <summary>
/// Per-row lookup outcome, written into the "Lookup Status" column and used to drive resume.
/// </summary>
public enum LookupStatus
{
    Pending,
    Found,
    NoPhone,
    InvalidVin,
    LookupError,
    OcrUncertain,
}

public static class LookupStatusExtensions
{
    public static string ToCellText(this LookupStatus status) => status switch
    {
        LookupStatus.Pending => "PENDING",
        LookupStatus.Found => "FOUND",
        LookupStatus.NoPhone => "NO PHONE",
        LookupStatus.InvalidVin => "INVALID VIN",
        LookupStatus.LookupError => "LOOKUP ERROR",
        LookupStatus.OcrUncertain => "OCR UNCERTAIN",
        _ => "PENDING",
    };

    public static LookupStatus? ParseCellText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text.Trim().ToUpperInvariant() switch
        {
            "PENDING" => LookupStatus.Pending,
            "FOUND" => LookupStatus.Found,
            "NO PHONE" or "NO PHONE FOUND" => LookupStatus.NoPhone,
            "INVALID VIN" => LookupStatus.InvalidVin,
            "LOOKUP ERROR" => LookupStatus.LookupError,
            "OCR UNCERTAIN" => LookupStatus.OcrUncertain,
            _ => null,
        };
    }

    /// <summary>
    /// Terminal statuses are never retried on resume: the row's outcome is final.
    /// Pending/LookupError/OcrUncertain are retried because a later run (fresh Reynolds
    /// state, better OCR light/zoom, etc.) might resolve them.
    /// </summary>
    public static bool IsTerminal(this LookupStatus status) =>
        status is LookupStatus.Found or LookupStatus.NoPhone or LookupStatus.InvalidVin;
}
