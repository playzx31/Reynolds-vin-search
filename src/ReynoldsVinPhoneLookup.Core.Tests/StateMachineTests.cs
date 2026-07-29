using ReynoldsVinPhoneLookup.Core.Excel;
using ReynoldsVinPhoneLookup.Core.Logging;
using ReynoldsVinPhoneLookup.Core.Mock;
using ReynoldsVinPhoneLookup.Core.Phone;
using ReynoldsVinPhoneLookup.Core.Workflow;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

public class StateMachineTests
{
    private sealed class RecordingLogger : IRunLogger
    {
        public List<LogEvent> Events { get; } = new();
        public void Log(LogEvent logEvent) => Events.Add(logEvent);
    }

    [Fact]
    public async Task ProcessRowAsync_HappyPath_VisitsExpectedStatesInOrder()
    {
        var vin = "1FTXW3BT5NEA1234X";
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin] = MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-1234"),
        };
        var driver = new MockReynoldsDriver(customers);
        var processor = new VinProcessor(driver, new VinProcessingOptions(), new RecordingLogger());

        var states = new List<ProcessingState>();
        processor.StateChanged += states.Add;

        var result = await processor.ProcessRowAsync(new RowRecord(2, vin, null, null, null), CancellationToken.None);

        Assert.Equal(LookupStatus.Found, result.Status);
        Assert.Equal(new[]
        {
            ProcessingState.ReadingVin,
            ProcessingState.FocusingReynolds,
            ProcessingState.EnteringVin,
            ProcessingState.WaitingForResult,
            ProcessingState.ReadingPhone,
            ProcessingState.ValidatingPhone,
            ProcessingState.ReturningToSearch,
        }, states);
    }

    [Fact]
    public async Task ProcessRowAsync_InvalidVin_NeverTouchesReynolds()
    {
        var driver = new MockReynoldsDriver(new Dictionary<string, MockCustomerRecord>());
        var processor = new VinProcessor(driver, new VinProcessingOptions(), new RecordingLogger());

        var states = new List<ProcessingState>();
        processor.StateChanged += states.Add;

        var result = await processor.ProcessRowAsync(new RowRecord(2, "NOT-A-VIN", null, null, null), CancellationToken.None);

        Assert.Equal(LookupStatus.InvalidVin, result.Status);
        Assert.Equal(new[] { ProcessingState.ReadingVin }, states);
        Assert.Equal(0, driver.EnterPressedCount);
        Assert.Equal(0, driver.ClearCount);
    }

    [Fact]
    public async Task ProcessRowAsync_NoPhoneOnScreen_ReturnsNoPhoneAndStillReturnsToSearch()
    {
        var vin = "1FTXW3BT5NEA1234X";
        var customers = new Dictionary<string, MockCustomerRecord> { [vin] = MockCustomerRecord.NoPhone() };
        var driver = new MockReynoldsDriver(customers);
        var processor = new VinProcessor(driver, new VinProcessingOptions(), new RecordingLogger());

        var result = await processor.ProcessRowAsync(new RowRecord(2, vin, null, null, null), CancellationToken.None);

        Assert.Equal(LookupStatus.NoPhone, result.Status);
        Assert.Null(result.PhoneDigits);
        Assert.Equal(1, driver.ReturnToSearchCount);
    }

    [Fact]
    public async Task ProcessRowAsync_ReynoldsTimeout_ReturnsLookupErrorWithoutThrowing()
    {
        var vin = "1FTXW3BT5NEA1234X";
        var customers = new Dictionary<string, MockCustomerRecord> { [vin] = MockCustomerRecord.Timeout() };
        var driver = new MockReynoldsDriver(customers);
        var options = new VinProcessingOptions { WaitForResultTimeout = TimeSpan.FromMilliseconds(50) };
        var processor = new VinProcessor(driver, options, new RecordingLogger());

        var result = await processor.ProcessRowAsync(new RowRecord(2, vin, null, null, null), CancellationToken.None);

        Assert.Equal(LookupStatus.LookupError, result.Status);
    }

    [Fact]
    public async Task ProcessRowAsync_EntersVinExactlyOnceAndPressesEnterExactlyOnce()
    {
        var vin = "1FTXW3BT5NEA1234X";
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin] = MockCustomerRecord.WithPhone(PhoneType.Phone, "586-555-1234"),
        };
        var driver = new MockReynoldsDriver(customers);
        var processor = new VinProcessor(driver, new VinProcessingOptions(), new RecordingLogger());

        await processor.ProcessRowAsync(new RowRecord(2, vin, null, null, null), CancellationToken.None);

        Assert.Equal(1, driver.EnterPressedCount);
        Assert.Equal(1, driver.ClearCount);
    }

    [Fact]
    public async Task ProcessRowAsync_ReynoldsNotForegroundAndCannotBeActivated_ReturnsLookupError()
    {
        var vin = "1FTXW3BT5NEA1234X";
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin] = MockCustomerRecord.WithPhone(PhoneType.Phone, "586-555-1234"),
        };
        var driver = new MockReynoldsDriver(customers) { SimulateNotForeground = true, FailToBringToForeground = true };
        var processor = new VinProcessor(driver, new VinProcessingOptions(), new RecordingLogger());

        var result = await processor.ProcessRowAsync(new RowRecord(2, vin, null, null, null), CancellationToken.None);

        Assert.Equal(LookupStatus.LookupError, result.Status);
        Assert.Equal(0, driver.EnterPressedCount);
    }
}
