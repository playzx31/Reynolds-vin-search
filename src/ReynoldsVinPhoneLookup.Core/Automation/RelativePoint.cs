namespace ReynoldsVinPhoneLookup.Core.Automation;

/// <summary>
/// A point expressed as a fraction (0.0-1.0) of the Reynolds window's client-area width/height,
/// so calibration survives the window being moved or resized. Convert to screen pixels with
/// <c>windowX + FractionX * windowWidth</c>.
/// </summary>
public sealed record RelativePoint(double FractionX, double FractionY);
