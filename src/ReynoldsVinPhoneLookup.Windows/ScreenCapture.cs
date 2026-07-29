using System.Drawing;
using System.Drawing.Imaging;

namespace ReynoldsVinPhoneLookup.Windows;

/// <summary>Captures a screen region as a bitmap for OCR. Never saves anything to disk unless diagnostics are explicitly enabled.</summary>
internal static class ScreenCapture
{
    public static Bitmap CaptureRegion(int screenX, int screenY, int width, int height)
    {
        var bitmap = new Bitmap(Math.Max(1, width), Math.Max(1, height), PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.CopyFromScreen(screenX, screenY, 0, 0, bitmap.Size);
        return bitmap;
    }
}
