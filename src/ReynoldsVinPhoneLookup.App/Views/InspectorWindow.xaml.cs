using System.Windows;
using System.Windows.Threading;
using ReynoldsVinPhoneLookup.Windows;

namespace ReynoldsVinPhoneLookup.App.Views;

public partial class InspectorWindow : Window
{
    public InspectorWindow()
    {
        InitializeComponent();
    }

    private void Capture_Click(object sender, RoutedEventArgs e)
    {
        var remaining = 3;
        Countdown.Text = remaining.ToString();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            remaining--;
            if (remaining <= 0)
            {
                timer.Stop();
                Countdown.Text = string.Empty;
                RunCapture();
            }
            else
            {
                Countdown.Text = remaining.ToString();
            }
        };
        timer.Start();
    }

    private void RunCapture()
    {
        using var reader = new UiAutomationReader();
        var inspector = new UiAutomationInspector(reader);
        var (x, y) = CalibrationCapture.GetCursorScreenPosition();
        var result = inspector.InspectAtScreenPoint(x, y);

        ResultBox.Text = !result.ElementFound
            ? $"No UI Automation element found at ({x}, {y})."
            : $"Position: ({x}, {y})\n" +
              $"AutomationId: {result.AutomationId}\n" +
              $"Name: {result.Name}\n" +
              $"ControlType: {result.ControlType}\n" +
              $"ClassName: {result.ClassName}\n" +
              $"ValuePatternAvailable: {result.ValuePatternAvailable}\n" +
              $"ValuePatternText: {result.ValuePatternText}\n" +
              $"Bounds: ({result.BoundsX}, {result.BoundsY}, {result.BoundsWidth}, {result.BoundsHeight})\n\n" +
              (result.ValuePatternAvailable
                  ? "This text IS exposed to UI Automation — the real driver can read it directly without OCR."
                  : "This text is NOT exposed via the Value pattern — calibrated OCR will likely be needed here.");
    }
}
