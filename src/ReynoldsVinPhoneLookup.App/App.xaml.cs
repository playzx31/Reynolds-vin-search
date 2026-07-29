using System.IO;
using System.Windows;
using ReynoldsVinPhoneLookup.Core.Logging;

namespace ReynoldsVinPhoneLookup.App;

public partial class App : Application
{
    public static string AppDataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ReynoldsVinPhoneLookup");

    public static string LogsDirectory { get; } = Path.Combine(AppDataDirectory, "logs");

    public static string CalibrationPath { get; } = Path.Combine(AppDataDirectory, "calibration.json");

    public static string SettingsPath { get; } = Path.Combine(AppDataDirectory, "settings.json");

    public static IRunLogger CreateRunLogger()
    {
        Directory.CreateDirectory(LogsDirectory);
        var fileName = $"run-{DateTime.Now:yyyyMMdd-HHmmss}.jsonl";
        return new JsonlLogger(Path.Combine(LogsDirectory, fileName));
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Directory.CreateDirectory(AppDataDirectory);
    }
}
