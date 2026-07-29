namespace ReynoldsVinPhoneLookup.Core.Automation;

/// <summary>
/// A rectangle expressed as fractions (0.0-1.0) of the Reynolds window's client-area size,
/// so a calibrated screen-capture region survives the window being moved or resized.
/// </summary>
public sealed record RelativeRect(double FractionX, double FractionY, double FractionWidth, double FractionHeight)
{
    public (int X, int Y, int Width, int Height) ToPixels(int windowWidth, int windowHeight)
    {
        return (
            (int)Math.Round(FractionX * windowWidth),
            (int)Math.Round(FractionY * windowHeight),
            (int)Math.Round(FractionWidth * windowWidth),
            (int)Math.Round(FractionHeight * windowHeight));
    }
}
