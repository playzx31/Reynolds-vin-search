namespace ReynoldsVinPhoneLookup.Core.Phone;

/// <summary>
/// A pixel-space bounding box for a piece of recognized text (OCR word/line, or a UI Automation
/// element's screen rectangle translated into the capture-region's coordinate space).
/// </summary>
public readonly record struct TextRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CenterX => X + Width / 2.0;
    public double CenterY => Y + Height / 2.0;

    public double VerticalOverlapRatio(TextRect other)
    {
        var overlap = Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y);
        var smallest = Math.Min(Height, other.Height);
        if (smallest <= 0)
        {
            return 0;
        }

        return Math.Max(0, overlap) / smallest;
    }

    public double HorizontalOverlapRatio(TextRect other)
    {
        var overlap = Math.Min(Right, other.Right) - Math.Max(X, other.X);
        var smallest = Math.Min(Width, other.Width);
        if (smallest <= 0)
        {
            return 0;
        }

        return Math.Max(0, overlap) / smallest;
    }

    public double CenterDistanceTo(TextRect other)
    {
        var dx = CenterX - other.CenterX;
        var dy = CenterY - other.CenterY;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
