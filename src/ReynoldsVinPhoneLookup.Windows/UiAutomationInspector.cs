using FlaUI.Core.AutomationElements;

namespace ReynoldsVinPhoneLookup.Windows;

/// <summary>Diagnostic snapshot of whatever UI Automation can see under a given screen point.</summary>
public sealed record InspectionResult(
    bool ElementFound,
    string? AutomationId,
    string? Name,
    string? ControlType,
    string? ClassName,
    bool ValuePatternAvailable,
    string? ValuePatternText,
    int BoundsX,
    int BoundsY,
    int BoundsWidth,
    int BoundsHeight)
{
    public static readonly InspectionResult NotFound = new(false, null, null, null, null, false, null, 0, 0, 0, 0);
}

/// <summary>
/// Backs the "Inspect Reynolds UI" tool: tells you, for whatever is under the cursor, whether
/// Reynolds exposes it (and its text) to UI Automation. If it does, the real driver can read
/// it directly (fast, exact, no OCR needed); if not, calibrated OCR is required instead. This
/// is the fastest way to find out tomorrow which approach Reynolds actually needs.
/// </summary>
public sealed class UiAutomationInspector
{
    private readonly UiAutomationReader _reader;

    public UiAutomationInspector(UiAutomationReader reader)
    {
        _reader = reader;
    }

    public InspectionResult InspectAtScreenPoint(int x, int y)
    {
        var element = _reader.ElementAtScreenPoint(x, y);
        if (element is null)
        {
            return InspectionResult.NotFound;
        }

        var valuePattern = element.Patterns.Value.PatternOrDefault;
        var bounds = element.BoundingRectangle;

        return new InspectionResult(
            ElementFound: true,
            AutomationId: element.AutomationId,
            Name: element.Name,
            ControlType: element.ControlType.ToString(),
            ClassName: element.ClassName,
            ValuePatternAvailable: valuePattern is not null,
            ValuePatternText: valuePattern?.Value.Value,
            BoundsX: (int)bounds.Left,
            BoundsY: (int)bounds.Top,
            BoundsWidth: (int)bounds.Width,
            BoundsHeight: (int)bounds.Height);
    }
}
