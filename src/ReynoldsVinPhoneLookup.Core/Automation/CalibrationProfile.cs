using System.Text.Json;
using System.Text.Json.Serialization;

namespace ReynoldsVinPhoneLookup.Core.Automation;

/// <summary>
/// Everything the automation needs to know about the real Reynolds screen, gathered once via
/// the Calibration Wizard. All positions are window-relative (see <see cref="RelativePoint"/> /
/// <see cref="RelativeRect"/>) so the profile survives the Reynolds window being moved or resized.
/// Stored as JSON so it can be inspected, hand-edited, or re-run without recompiling.
/// </summary>
public sealed class CalibrationProfile
{
    /// <summary>Substring (case-insensitive) expected in the Reynolds window title, used to find it among all open windows.</summary>
    public string WindowTitleContains { get; set; } = string.Empty;

    /// <summary>Where to click/focus to select the VIN input field, relative to the Reynolds window.</summary>
    public RelativePoint? VinFieldPosition { get; set; }

    /// <summary>The customer-information region to capture and read (name/address/phone), relative to the Reynolds window.</summary>
    public RelativeRect? CustomerInfoRegion { get; set; }

    /// <summary>What to do (if anything) to get back to a clearable VIN field after reading a result.</summary>
    public ReturnToSearchAction ReturnToSearch { get; set; } = ReturnToSearchAction.NoActionNeeded();

    public WaitStrategy WaitStrategy { get; set; } = WaitStrategy.PhoneLabelAppears;

    /// <summary>Only used when <see cref="WaitStrategy"/> is <see cref="Automation.WaitStrategy.AnchorTextAppears"/>.</summary>
    public string? AnchorText { get; set; }

    public int WaitTimeoutSeconds { get; set; } = 15;

    public int WaitPollIntervalMilliseconds { get; set; } = 500;

    /// <summary>Max additional OCR captures to attempt if the first read is low-confidence/ambiguous, per spec (2-3 total).</summary>
    public int MaxOcrAttempts { get; set; } = 3;

    public DateTime? CalibratedAtUtc { get; set; }

    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(WindowTitleContains) &&
        VinFieldPosition is not null &&
        CustomerInfoRegion is not null;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static CalibrationProfile FromJson(string json) =>
        JsonSerializer.Deserialize<CalibrationProfile>(json, JsonOptions)
        ?? throw new InvalidDataException("Calibration file is empty or invalid.");

    public void Save(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, ToJson());
    }

    public static CalibrationProfile Load(string path) => FromJson(File.ReadAllText(path));
}
