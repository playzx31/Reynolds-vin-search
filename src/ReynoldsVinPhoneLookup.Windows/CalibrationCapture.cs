namespace ReynoldsVinPhoneLookup.Windows;

/// <summary>
/// Public capture helpers the Calibration Wizard (App project) uses to turn "the user clicked
/// here" / "the user dragged this rectangle" into window-relative calibration values, without
/// the wizard needing to know about Win32 P/Invoke details directly.
/// </summary>
public static class CalibrationCapture
{
    public sealed record CapturedWindow(string Title, int ClientLeft, int ClientTop, int ClientWidth, int ClientHeight);

    public static (int X, int Y) GetCursorScreenPosition() => Win32Interop.GetCursorScreenPosition();

    /// <summary>Identifies the top-level window currently under the mouse cursor and its client-area bounds.</summary>
    public static CapturedWindow? GetTopLevelWindowAtCursor()
    {
        var (x, y) = Win32Interop.GetCursorScreenPosition();
        var hWnd = Win32Interop.GetTopLevelWindowAt(x, y);
        if (hWnd == IntPtr.Zero)
        {
            return null;
        }

        var title = Win32Interop.GetWindowTitle(hWnd);
        var client = WindowLocator.GetClientAreaInScreenCoordinates(hWnd);
        return new CapturedWindow(title, client.Left, client.Top, client.Width, client.Height);
    }

    /// <summary>
    /// Re-resolves a previously-identified window by title substring and returns its current
    /// client-area rectangle, so a freshly-drawn screen rectangle (e.g. the customer-info region)
    /// can be converted into fractions relative to that same window.
    /// </summary>
    public static (int Left, int Top, int Width, int Height)? GetClientAreaByTitle(string titleSubstring)
    {
        var window = WindowLocator.FindByTitleSubstring(titleSubstring);
        if (window is null)
        {
            return null;
        }

        var client = WindowLocator.GetClientAreaInScreenCoordinates(window.Handle);
        return (client.Left, client.Top, client.Width, client.Height);
    }

    public static bool BringToForegroundByTitle(string titleSubstring)
    {
        var window = WindowLocator.FindByTitleSubstring(titleSubstring);
        return window is not null && WindowLocator.BringToForeground(window.Handle);
    }
}
