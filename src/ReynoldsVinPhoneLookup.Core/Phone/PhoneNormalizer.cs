using System.Text;

namespace ReynoldsVinPhoneLookup.Core.Phone;

/// <summary>
/// Normalizes a raw phone-number-looking string read from Reynolds (via OCR or UI Automation)
/// into exactly 10 digits, or rejects it. Never invents digits.
/// </summary>
public static class PhoneNormalizer
{
    /// <summary>
    /// Attempts to normalize <paramref name="raw"/> into a 10-digit North American phone number.
    /// Returns false (with <paramref name="digits"/> set to null) if the value cannot be
    /// confidently resolved to exactly 10 digits.
    /// </summary>
    public static bool TryNormalize(string? raw, out string? digits)
    {
        digits = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var onlyDigits = new StringBuilder();
        foreach (var c in raw)
        {
            if (char.IsDigit(c))
            {
                onlyDigits.Append(c);
            }
        }

        var candidate = onlyDigits.ToString();

        // Strip a leading US/Canada country code (1) when the remainder is a valid 10-digit number.
        if (candidate.Length == 11 && candidate[0] == '1')
        {
            candidate = candidate.Substring(1);
        }

        if (candidate.Length != 10)
        {
            return false;
        }

        // A valid NANP number cannot start with 0 or 1 in the area code or exchange.
        if (candidate[0] is '0' or '1' || candidate[3] is '0' or '1')
        {
            return false;
        }

        digits = candidate;
        return true;
    }

    /// <summary>
    /// Formats a normalized 10-digit number for display/logging as 586-555-1234.
    /// Does not alter what is written to Excel (Excel receives the raw 10-digit value).
    /// </summary>
    public static string FormatForDisplay(string tenDigits)
    {
        if (tenDigits.Length != 10)
        {
            return tenDigits;
        }

        return $"{tenDigits[..3]}-{tenDigits[3..6]}-{tenDigits[6..]}";
    }
}
