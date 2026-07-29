using ReynoldsVinPhoneLookup.Core.Excel;
using ReynoldsVinPhoneLookup.Core.Logging;
using ReynoldsVinPhoneLookup.Core.Mock;
using ReynoldsVinPhoneLookup.Core.Phone;
using ReynoldsVinPhoneLookup.Core.Workflow;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

/// <summary>
/// The nine mock scenarios from the project spec, run end-to-end: a real temp .xlsx read via
/// ExcelWorkbookService, processed by BatchRunner against MockReynoldsDriver, and the resulting
/// workbook re-read from disk to confirm what actually got written.
/// </summary>
public class MockReynoldsEndToEndTests : IDisposable
{
    private sealed class NullLogger : IRunLogger
    {
        public void Log(LogEvent logEvent) { }
    }

    private readonly List<string> _tempFiles = new();

    private string NewWorkbook(params string[] vins)
    {
        var rows = vins.Select(v => new[] { v, (string?)null });
        var path = TestWorkbooks.Create(new[] { "VIN", "Phone" }, rows);
        _tempFiles.Add(path);
        return path;
    }

    [Fact]
    public async Task Case1_PlainPhoneLabel_ExpectedPhoneWritten()
    {
        const string vin = "1FTXW3BT5NEA1234X";
        var path = NewWorkbook(vin);
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin] = MockCustomerRecord.WithPhone(PhoneType.Phone, "586-555-1111"),
        };

        var (rows, _) = await RunAsync(path, customers);

        Assert.Equal("5865551111", rows[0].Phone);
        Assert.Equal(LookupStatus.Found, rows[0].Status);
    }

    [Fact]
    public async Task Case2_HomePhone_ExpectedPhoneWritten()
    {
        const string vin = "1FTXW3BT5NEA1234X";
        var path = NewWorkbook(vin);
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin] = MockCustomerRecord.WithPhone(PhoneType.Home, "586-555-2222"),
        };

        var (rows, _) = await RunAsync(path, customers);

        Assert.Equal("5865552222", rows[0].Phone);
        Assert.Equal(LookupStatus.Found, rows[0].Status);
    }

    [Fact]
    public async Task Case3_CellPhone_ExpectedPhoneWritten()
    {
        const string vin = "1FTXW3BT5NEA1234X";
        var path = NewWorkbook(vin);
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin] = MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-3333"),
        };

        var (rows, _) = await RunAsync(path, customers);

        Assert.Equal("5865553333", rows[0].Phone);
    }

    [Fact]
    public async Task Case4_CellAndHomeBothPresent_CellWins()
    {
        const string vin = "1FTXW3BT5NEA1234X";
        var path = NewWorkbook(vin);
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin] = MockCustomerRecord.WithPhones((PhoneType.Cell, "586-555-4444"), (PhoneType.Home, "586-555-5555")),
        };

        var (rows, _) = await RunAsync(path, customers);

        Assert.Equal("5865554444", rows[0].Phone);
    }

    [Fact]
    public async Task Case5_NoPhoneDisplayed_BlankAndMarkedNoPhone()
    {
        const string vin = "1FTXW3BT5NEA1234X";
        var path = NewWorkbook(vin);
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin] = MockCustomerRecord.NoPhone(),
        };

        var (rows, summary) = await RunAsync(path, customers);

        Assert.True(string.IsNullOrEmpty(rows[0].Phone));
        Assert.Equal(LookupStatus.NoPhone, rows[0].Status);
        Assert.Equal(1, summary.NoPhoneFound);
    }

    [Fact]
    public async Task Case6_FormattedOcrText_NormalizesToPlainDigits()
    {
        const string vin = "1FTXW3BT5NEA1234X";
        var path = NewWorkbook(vin);
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin] = MockCustomerRecord.WithPhone(PhoneType.Phone, "(586) 555-6666"),
        };

        var (rows, _) = await RunAsync(path, customers);

        Assert.Equal("5865556666", rows[0].Phone);
    }

    [Fact]
    public async Task Case7_OcrUncertainty_BlankAndMarkedOcrUncertain()
    {
        const string vin = "1FTXW3BT5NEA1234X";
        var path = NewWorkbook(vin);
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            // A phone label is present, but the recognized value doesn't resolve to a valid
            // 10-digit number (simulating unreadable/low-confidence OCR text).
            [vin] = MockCustomerRecord.LowConfidence("5B6-5S5-66G6"),
        };

        var (rows, summary) = await RunAsync(path, customers);

        Assert.True(string.IsNullOrEmpty(rows[0].Phone));
        Assert.Equal(LookupStatus.OcrUncertain, rows[0].Status);
        Assert.Equal(1, summary.OcrUncertain);
    }

    [Fact]
    public async Task Case8_InvalidVin_SkipsReynoldsAndMarksInvalidVin()
    {
        var path = NewWorkbook("NOT-A-VALID-VIN");
        var customers = new Dictionary<string, MockCustomerRecord>();

        var (rows, summary) = await RunAsync(path, customers);

        Assert.Equal(LookupStatus.InvalidVin, rows[0].Status);
        Assert.True(string.IsNullOrEmpty(rows[0].Phone));
        Assert.Equal(1, summary.InvalidVin);
    }

    [Fact]
    public async Task Case9_ReynoldsTimeout_LogsLookupErrorAndContinuesToNextVin()
    {
        const string timeoutVin = "1FTXW3BT5NEA1234X";
        const string okVin = "3FA6P0H74ER123456";
        var path = NewWorkbook(timeoutVin, okVin);
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [timeoutVin] = MockCustomerRecord.Timeout(),
            [okVin] = MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-9999"),
        };

        var (rows, summary) = await RunAsync(path, customers, waitTimeout: TimeSpan.FromMilliseconds(50));

        Assert.Equal(LookupStatus.LookupError, rows[0].Status);
        Assert.Equal(LookupStatus.Found, rows[1].Status);
        Assert.Equal("5865559999", rows[1].Phone);
        Assert.Equal(1, summary.LookupErrors);
        Assert.Equal(1, summary.PhoneFound);
    }

    [Fact]
    public async Task FullBatch_SavesAfterEveryRowNotJustAtTheEnd()
    {
        const string vin1 = "1FTXW3BT5NEA1234X";
        const string vin2 = "3FA6P0H74ER123456";
        var path = NewWorkbook(vin1, vin2);
        var customers = new Dictionary<string, MockCustomerRecord>
        {
            [vin1] = MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-1010"),
            [vin2] = MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-2020"),
        };

        using var workbook = ExcelWorkbookService.Open(path);
        var driver = new MockReynoldsDriver(customers);
        var runner = new BatchRunner(workbook, driver, new VinProcessingOptions(), new NullLogger());

        var savesObservedAfterFirstRow = false;
        runner.RowProcessed += (row, _) =>
        {
            if (row.RowNumber == 2)
            {
                // The workbook on disk should already reflect row 2's result before row 3 runs.
                using var midRunCheck = ExcelWorkbookService.Open(path);
                var midRows = midRunCheck.GetRows();
                savesObservedAfterFirstRow = midRows[0].Phone == "5865551010";
            }
        };

        await runner.RunAsync(CancellationToken.None);

        Assert.True(savesObservedAfterFirstRow);
    }

    private async Task<(List<RowRecord> Rows, BatchSummary Summary)> RunAsync(
        string path, Dictionary<string, MockCustomerRecord> customers, TimeSpan? waitTimeout = null)
    {
        using var workbook = ExcelWorkbookService.Open(path);
        var driver = new MockReynoldsDriver(customers);
        var options = new VinProcessingOptions
        {
            WaitForResultTimeout = waitTimeout ?? TimeSpan.FromSeconds(5),
        };
        var runner = new BatchRunner(workbook, driver, options, new NullLogger());

        var summary = await runner.RunAsync(CancellationToken.None);
        return (workbook.GetRows().ToList(), summary);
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
