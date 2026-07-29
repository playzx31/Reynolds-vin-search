using ReynoldsVinPhoneLookup.Core.Automation;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

public class CalibrationProfileTests : IDisposable
{
    private readonly List<string> _tempFiles = new();

    [Fact]
    public void RoundTrip_PreservesAllFields()
    {
        var profile = new CalibrationProfile
        {
            WindowTitleContains = "Reynolds",
            VinFieldPosition = new RelativePoint(0.41, 0.12),
            CustomerInfoRegion = new RelativeRect(0.1, 0.2, 0.5, 0.3),
            ReturnToSearch = ReturnToSearchAction.PressKey("ESCAPE"),
            WaitStrategy = WaitStrategy.AnchorTextAppears,
            AnchorText = "Customer Information",
            WaitTimeoutSeconds = 12,
            WaitPollIntervalMilliseconds = 250,
            MaxOcrAttempts = 2,
            CalibratedAtUtc = new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc),
        };

        var json = profile.ToJson();
        var restored = CalibrationProfile.FromJson(json);

        Assert.Equal(profile.WindowTitleContains, restored.WindowTitleContains);
        Assert.Equal(profile.VinFieldPosition, restored.VinFieldPosition);
        Assert.Equal(profile.CustomerInfoRegion, restored.CustomerInfoRegion);
        Assert.Equal(profile.ReturnToSearch, restored.ReturnToSearch);
        Assert.Equal(profile.WaitStrategy, restored.WaitStrategy);
        Assert.Equal(profile.AnchorText, restored.AnchorText);
        Assert.Equal(profile.WaitTimeoutSeconds, restored.WaitTimeoutSeconds);
        Assert.Equal(profile.MaxOcrAttempts, restored.MaxOcrAttempts);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsThroughDisk()
    {
        var path = Path.Combine(Path.GetTempPath(), $"calibration-{Guid.NewGuid():N}.json");
        _tempFiles.Add(path);

        var profile = new CalibrationProfile
        {
            WindowTitleContains = "Reynolds ERA-IGNITE",
            VinFieldPosition = new RelativePoint(0.5, 0.1),
            CustomerInfoRegion = new RelativeRect(0.05, 0.15, 0.6, 0.4),
        };

        profile.Save(path);
        var restored = CalibrationProfile.Load(path);

        Assert.Equal(profile.WindowTitleContains, restored.WindowTitleContains);
        Assert.True(restored.IsComplete);
    }

    [Fact]
    public void IsComplete_FalseUntilWindowVinAndRegionAreAllSet()
    {
        var profile = new CalibrationProfile();
        Assert.False(profile.IsComplete);

        profile.WindowTitleContains = "Reynolds";
        Assert.False(profile.IsComplete);

        profile.VinFieldPosition = new RelativePoint(0.4, 0.1);
        Assert.False(profile.IsComplete);

        profile.CustomerInfoRegion = new RelativeRect(0, 0, 1, 1);
        Assert.True(profile.IsComplete);
    }

    [Fact]
    public void RelativeRect_ConvertsToPixelsForAGivenWindowSize()
    {
        var rect = new RelativeRect(0.1, 0.2, 0.5, 0.25);
        var (x, y, w, h) = rect.ToPixels(1000, 800);

        Assert.Equal(100, x);
        Assert.Equal(160, y);
        Assert.Equal(500, w);
        Assert.Equal(200, h);
    }

    public void Dispose()
    {
        foreach (var file in _tempFiles)
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }
}
