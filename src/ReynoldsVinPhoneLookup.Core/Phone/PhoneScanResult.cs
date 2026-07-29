namespace ReynoldsVinPhoneLookup.Core.Phone;

/// <summary>
/// Result of scanning the customer-information region for phone numbers: the candidates found,
/// plus whether a phone-related label was seen without a value that could be confidently
/// resolved. That distinguishes "no phone field is present" (safe to mark NO PHONE) from
/// "a phone field is present but couldn't be read" (should be marked OCR UNCERTAIN, not blank-as-if-absent).
/// </summary>
public sealed record PhoneScanResult(IReadOnlyList<PhoneCandidate> Candidates, bool HasUnresolvedLabel)
{
    public static readonly PhoneScanResult Empty = new(Array.Empty<PhoneCandidate>(), false);
}
