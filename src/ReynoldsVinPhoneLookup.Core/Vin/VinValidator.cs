using System.Text.RegularExpressions;

namespace ReynoldsVinPhoneLookup.Core.Vin;

/// <summary>
/// Validates and normalizes VINs before they are sent to Reynolds.
/// </summary>
public static partial class VinValidator
{
    // ISO 3779: VINs never contain the letters I, O, or Q (to avoid confusion with 1 and 0).
    [GeneratedRegex("^[A-HJ-NPR-Z0-9]{17}$")]
    private static partial Regex ValidVinPattern();

    /// <summary>
    /// Trims and upper-cases a raw VIN value exactly as it should be sent to Reynolds and logged.
    /// </summary>
    public static string Normalize(string? rawVin)
    {
        if (rawVin is null)
        {
            return string.Empty;
        }

        return rawVin.Trim().ToUpperInvariant();
    }

    /// <summary>
    /// True when the normalized VIN is a well-formed 17-character VIN.
    /// This does not verify the check digit or decode the VIN; it only rules out
    /// blank, truncated, or clearly-not-a-VIN values before a Reynolds lookup is attempted.
    /// </summary>
    public static bool IsValid(string? rawVin)
    {
        var normalized = Normalize(rawVin);
        return normalized.Length == 17 && ValidVinPattern().IsMatch(normalized);
    }
}
