using static ReynoldsVinPhoneLookup.Windows.Win32Interop;

namespace ReynoldsVinPhoneLookup.Windows;

internal sealed record WindowInfo(IntPtr Handle, string Title, RECT Bounds);

/// <summary>
/// Finds top-level windows by a case-insensitive title substring, so the Reynolds window can
/// be located (and re-located after it moves/resizes) without hard-coding its exact title.
/// </summary>
internal static class WindowLocator
{
    public static IReadOnlyList<WindowInfo> ListVisibleWindows()
    {
        var windows = new List<WindowInfo>();

        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd))
            {
                return true;
            }

            var title = GetWindowTitle(hWnd);
            if (string.IsNullOrWhiteSpace(title))
            {
                return true;
            }

            GetWindowRect(hWnd, out var rect);
            windows.Add(new WindowInfo(hWnd, title, rect));
            return true;
        }, IntPtr.Zero);

        return windows;
    }

    public static WindowInfo? FindByTitleSubstring(string titleSubstring)
    {
        if (string.IsNullOrWhiteSpace(titleSubstring))
        {
            return null;
        }

        return ListVisibleWindows()
            .FirstOrDefault(w => w.Title.Contains(titleSubstring, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsForeground(IntPtr hWnd) => GetForegroundWindow() == hWnd;

    public static bool BringToForeground(IntPtr hWnd)
    {
        ShowWindow(hWnd, SW_RESTORE);
        return SetForegroundWindow(hWnd);
    }

    /// <summary>Client-area rectangle, in screen coordinates (top-left origin), for computing relative positions.</summary>
    public static RECT GetClientAreaInScreenCoordinates(IntPtr hWnd)
    {
        GetClientRect(hWnd, out var client);
        var (screenX, screenY) = ClientPointToScreen(hWnd, 0, 0);
        return new RECT
        {
            Left = screenX,
            Top = screenY,
            Right = screenX + client.Width,
            Bottom = screenY + client.Height,
        };
    }
}
