using ReynoldsVinPhoneLookup.Core.Automation;
using ReynoldsVinPhoneLookup.Core.Phone;

namespace ReynoldsVinPhoneLookup.Core.Mock;

/// <summary>
/// An in-memory stand-in for Reynolds, keyed by VIN, so the whole application (Excel, VIN
/// validation, phone normalization, label association, state machine, batch runner, resume) can
/// be exercised end-to-end without real Reynolds access. Runs the exact same
/// <see cref="PhoneLabelMatcher"/> association logic a real OCR/UIA read would use.
/// </summary>
public sealed class MockReynoldsDriver : IReynoldsDriver
{
    private enum ScreenState { SearchScreen, Loading, ResultScreen }

    private readonly IReadOnlyDictionary<string, MockCustomerRecord> _customers;
    private readonly TimeSpan _simulatedLookupDelay;
    private ScreenState _screenState = ScreenState.SearchScreen;
    private string _currentVin = string.Empty;
    private MockCustomerRecord? _activeRecord;

    /// <summary>Set true to simulate some other window being in the foreground (window-safety testing).</summary>
    public bool SimulateNotForeground { get; set; }

    /// <summary>Set true to simulate Reynolds refusing to come to the foreground.</summary>
    public bool FailToBringToForeground { get; set; }

    public int EnterPressedCount { get; private set; }
    public int ClearCount { get; private set; }
    public int ReturnToSearchCount { get; private set; }

    public MockReynoldsDriver(IReadOnlyDictionary<string, MockCustomerRecord> customers, TimeSpan? simulatedLookupDelay = null)
    {
        _customers = customers;
        _simulatedLookupDelay = simulatedLookupDelay ?? TimeSpan.FromMilliseconds(20);
    }

    public Task<bool> IsReynoldsForegroundAsync(CancellationToken cancellationToken) =>
        Task.FromResult(!SimulateNotForeground);

    public Task<bool> BringReynoldsToForegroundAsync(CancellationToken cancellationToken)
    {
        if (FailToBringToForeground)
        {
            return Task.FromResult(false);
        }

        SimulateNotForeground = false;
        return Task.FromResult(true);
    }

    public Task ClearVinFieldAsync(CancellationToken cancellationToken)
    {
        _currentVin = string.Empty;
        ClearCount++;
        _screenState = ScreenState.SearchScreen;
        return Task.CompletedTask;
    }

    public Task EnterVinAsync(string vin, CancellationToken cancellationToken)
    {
        _currentVin = vin;
        return Task.CompletedTask;
    }

    public Task SubmitAsync(CancellationToken cancellationToken)
    {
        EnterPressedCount++;
        _customers.TryGetValue(_currentVin, out _activeRecord);
        _screenState = ScreenState.Loading;
        return Task.CompletedTask;
    }

    public async Task<ReynoldsWaitResult> WaitForResultAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var record = _activeRecord;

        if (record?.SimulateTimeout == true)
        {
            await Task.Delay(timeout, cancellationToken);
            return new ReynoldsWaitResult(false, stopwatch.Elapsed, "Timed out waiting for the Reynolds result screen.");
        }

        await Task.Delay(_simulatedLookupDelay, cancellationToken);
        _screenState = ScreenState.ResultScreen;
        return new ReynoldsWaitResult(true, stopwatch.Elapsed, "Result screen detected.");
    }

    public Task<PhoneScanResult> ReadPhoneRegionAsync(CancellationToken cancellationToken)
    {
        if (_screenState != ScreenState.ResultScreen || _activeRecord is null)
        {
            return Task.FromResult(PhoneScanResult.Empty);
        }

        var blocks = BuildTextBlocks(_activeRecord);
        var result = PhoneLabelMatcher.Scan(blocks);
        return Task.FromResult(result);
    }

    public Task ReturnToSearchAsync(CancellationToken cancellationToken)
    {
        ReturnToSearchCount++;
        _screenState = ScreenState.SearchScreen;
        return Task.CompletedTask;
    }

    private static IReadOnlyList<TextBlock> BuildTextBlocks(MockCustomerRecord record)
    {
        var blocks = new List<TextBlock>
        {
            new("Customer Name: Test Customer", new TextRect(0, 0, 220, 20), 100),
        };

        var confidence = record.SimulateLowConfidenceOcr ? 35d : 98d;
        var row = 1;
        foreach (var (type, rawText) in record.PhoneFields)
        {
            var y = row * 30;
            blocks.Add(new TextBlock(LabelTextFor(type), new TextRect(0, y, 90, 20), confidence));
            blocks.Add(new TextBlock(rawText, new TextRect(120, y, 100, 20), confidence));
            row++;
        }

        return blocks;
    }

    private static string LabelTextFor(PhoneType type) => type switch
    {
        PhoneType.Cell => "Cell Phone",
        PhoneType.Home => "Home Phone",
        PhoneType.Work => "Work Phone",
        _ => "Phone",
    };
}
