using System.Drawing;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using ReynoldsVinPhoneLookup.Core.Phone;

namespace ReynoldsVinPhoneLookup.Windows;

/// <summary>
/// Reads visible text via Windows UI Automation instead of OCR when Reynolds exposes its
/// controls to the accessibility tree (preferred: it's exact text, not a recognition guess).
/// <see cref="WindowsReynoldsDriver"/> falls back to <see cref="OcrEngine"/> when this finds
/// nothing usable — which UI technology Reynolds actually uses is unknown until calibration
/// tomorrow (see the "Inspect Reynolds UI" diagnostic, <see cref="UiAutomationInspector"/>).
/// </summary>
public sealed class UiAutomationReader : IDisposable
{
    private const int MaxWalkDepth = 8;
    private const int MaxElements = 800;

    private readonly UIA3Automation _automation = new();

    public UIA3Automation Automation => _automation;

    public Window? FindWindowByTitleSubstring(string titleSubstring)
    {
        var desktop = _automation.GetDesktop();
        return desktop.FindAllChildren(cf => cf.ByControlType(ControlType.Window))
            .Select(e => e.AsWindow())
            .FirstOrDefault(w => (w.Name ?? string.Empty).Contains(titleSubstring, StringComparison.OrdinalIgnoreCase));
    }

    public AutomationElement? ElementAtScreenPoint(int x, int y) => _automation.FromPoint(new Point(x, y));

    /// <summary>
    /// Reads every descendant of <paramref name="root"/> whose bounding rectangle intersects
    /// <paramref name="screenRegion"/>, returning text blocks with coordinates relative to the
    /// region's top-left corner (matching <see cref="OcrEngine"/>'s coordinate space) so both
    /// sources can feed the same <see cref="PhoneLabelMatcher"/>.
    /// </summary>
    public IReadOnlyList<TextBlock> ReadRegionText(AutomationElement root, Rectangle screenRegion)
    {
        var blocks = new List<TextBlock>();
        WalkAndCollect(root, screenRegion, blocks, depth: 0);
        return blocks;
    }

    private static void WalkAndCollect(AutomationElement element, Rectangle screenRegion, List<TextBlock> blocks, int depth)
    {
        if (depth > MaxWalkDepth || blocks.Count > MaxElements)
        {
            return;
        }

        try
        {
            var bounds = element.BoundingRectangle;
            var elementRect = new Rectangle((int)bounds.Left, (int)bounds.Top, (int)bounds.Width, (int)bounds.Height);

            if (elementRect.Width > 0 && elementRect.Height > 0 && elementRect.IntersectsWith(screenRegion))
            {
                var text = ReadElementText(element);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    var relativeX = elementRect.X - screenRegion.X;
                    var relativeY = elementRect.Y - screenRegion.Y;
                    blocks.Add(new TextBlock(text.Trim(), new TextRect(relativeX, relativeY, elementRect.Width, elementRect.Height), 100));
                }
            }

            foreach (var child in element.FindAllChildren())
            {
                WalkAndCollect(child, screenRegion, blocks, depth + 1);
            }
        }
        catch
        {
            // A control can throw (e.g. it was torn down mid-walk); skip it rather than aborting the whole read.
        }
    }

    private static string? ReadElementText(AutomationElement element)
    {
        var valuePattern = element.Patterns.Value.PatternOrDefault;
        if (valuePattern is not null)
        {
            var value = valuePattern.Value.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return element.Name;
    }

    public void Dispose() => _automation.Dispose();
}
