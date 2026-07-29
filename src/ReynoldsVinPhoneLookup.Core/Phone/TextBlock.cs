namespace ReynoldsVinPhoneLookup.Core.Phone;

/// <summary>
/// A single recognized piece of text with its location and confidence, produced either by
/// OCR (Tesseract word/line output) or by reading a UI Automation element's text/value.
/// </summary>
/// <param name="Text">The recognized text, exactly as read (not yet normalized).</param>
/// <param name="BoundingBox">Location of this text within the captured customer-information region.</param>
/// <param name="Confidence">0-100. UI Automation reads should use 100 (exact text, not recognized).</param>
public readonly record struct TextBlock(string Text, TextRect BoundingBox, double Confidence);
