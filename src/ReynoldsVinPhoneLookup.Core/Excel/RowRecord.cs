namespace ReynoldsVinPhoneLookup.Core.Excel;

/// <summary>
/// One data row from the workbook: its Excel row number and the current values of the
/// VIN/Phone/Status/Timestamp columns (whichever of the latter three already exist).
/// </summary>
public sealed record RowRecord(
    int RowNumber,
    string RawVin,
    string? Phone,
    LookupStatus? Status,
    DateTime? Timestamp)
{
    /// <summary>
    /// True if this row should be skipped on a resumed run: a terminal status was recorded,
    /// or (for spreadsheets that already had phone numbers filled in before this status column
    /// existed) the Phone cell already holds a normalizable 10-digit number.
    /// </summary>
    public bool IsComplete()
    {
        if (Status is { } status && status.IsTerminal())
        {
            return true;
        }

        return Phone.HasValidDigits();
    }
}

internal static class PhoneCellExtensions
{
    public static bool HasValidDigits(this string? phoneCellValue) =>
        Core.Phone.PhoneNormalizer.TryNormalize(phoneCellValue, out _);
}
