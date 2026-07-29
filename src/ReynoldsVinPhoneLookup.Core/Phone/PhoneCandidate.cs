namespace ReynoldsVinPhoneLookup.Core.Phone;

/// <summary>
/// A phone number found on the Reynolds customer screen, already normalized to 10 digits,
/// together with the label type it was associated with (if any) and the source text block.
/// </summary>
/// <param name="Type">The phone type inferred from the nearby label, or Unknown if none found.</param>
/// <param name="Digits">Exactly 10 digits, no formatting.</param>
/// <param name="Confidence">0-100 confidence carried from the source text block(s).</param>
/// <param name="Source">The text block the digits were read from (for logging/diagnostics).</param>
public readonly record struct PhoneCandidate(PhoneType Type, string Digits, double Confidence, TextBlock Source);
