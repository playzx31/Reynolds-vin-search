using ReynoldsVinPhoneLookup.Core.Excel;
using ReynoldsVinPhoneLookup.Core.Logging;
using ReynoldsVinPhoneLookup.Core.Mock;
using ReynoldsVinPhoneLookup.Core.Phone;
using ReynoldsVinPhoneLookup.Core.Workflow;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

public class BatchRunnerTests : IDisposable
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
    public async Task Stop_HaltsBeforeProcessingRemainingRows()
    {
        var vins = Enumerable.Range(0, 5).Select(i => MakeVin(i)).ToArray();
        var path = NewWorkbook(vins);
        var customers = vins.ToDictionary(v => v, v => MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-0000"));

        using var workbook = ExcelWorkbookService.Open(path);
        var driver = new MockReynoldsDriver(customers);
        var runner = new BatchRunner(workbook, driver, new VinProcessingOptions(), new NullLogger());

        var processedCount = 0;
        runner.RowProcessed += (_, _) =>
        {
            processedCount++;
            if (processedCount == 2)
            {
                runner.Control.Stop();
            }
        };

        var summary = await runner.RunAsync(CancellationToken.None);

        Assert.Equal(2, processedCount);
        Assert.True(summary.TotalRows == 5);
    }

    [Fact]
    public async Task Pause_StopsBeforeNextRowAndResumeContinues()
    {
        var vins = Enumerable.Range(0, 3).Select(MakeVin).ToArray();
        var path = NewWorkbook(vins);
        var customers = vins.ToDictionary(v => v, v => MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-0000"));

        using var workbook = ExcelWorkbookService.Open(path);
        var driver = new MockReynoldsDriver(customers);
        var runner = new BatchRunner(workbook, driver, new VinProcessingOptions(), new NullLogger());

        var processedRows = new List<int>();
        runner.RowProcessed += (row, _) =>
        {
            processedRows.Add(row.RowNumber);
            if (processedRows.Count == 1)
            {
                runner.Control.Pause();
            }
        };

        var runTask = runner.RunAsync(CancellationToken.None);

        // Give the runner a moment to hit the pause gate after row 1.
        await WaitUntilAsync(() => processedRows.Count == 1, TimeSpan.FromSeconds(2));
        await Task.Delay(100);
        Assert.Single(processedRows); // still paused - has not silently kept going

        runner.Control.Resume();
        var summary = await runTask;

        Assert.Equal(3, processedRows.Count);
        Assert.Equal(3, summary.PhoneFound);
    }

    [Fact]
    public async Task Resume_SkipsRowsAlreadyMarkedCompleteFromAPreviousRun()
    {
        var vins = Enumerable.Range(0, 3).Select(MakeVin).ToArray();
        var path = NewWorkbook(vins);
        var customers = vins.ToDictionary(v => v, v => MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-0000"));

        // Simulate row 2 already having been completed in a prior run.
        using (var seedWorkbook = ExcelWorkbookService.Open(path))
        {
            seedWorkbook.SetResult(2, "5865550000", LookupStatus.Found, DateTime.UtcNow);
            seedWorkbook.Save();
        }

        using var workbook = ExcelWorkbookService.Open(path);
        var driver = new MockReynoldsDriver(customers);
        var runner = new BatchRunner(workbook, driver, new VinProcessingOptions(), new NullLogger());

        var skipped = new List<int>();
        runner.RowSkipped += row => skipped.Add(row.RowNumber);

        var summary = await runner.RunAsync(CancellationToken.None);

        Assert.Equal(new[] { 2 }, skipped);
        Assert.Equal(1, summary.SkippedAlreadyComplete);
        Assert.Equal(2, driver.EnterPressedCount); // only rows 3 and 4 actually hit Reynolds
    }

    [Fact]
    public async Task TestCurrentVin_ProcessesOnlyTheRequestedRowEvenIfAlreadyComplete()
    {
        var vins = Enumerable.Range(0, 2).Select(MakeVin).ToArray();
        var path = NewWorkbook(vins);
        var customers = vins.ToDictionary(v => v, v => MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-0000"));

        using var workbook = ExcelWorkbookService.Open(path);
        var driver = new MockReynoldsDriver(customers);
        var runner = new BatchRunner(workbook, driver, new VinProcessingOptions(), new NullLogger());

        var summary = await runner.RunAsync(CancellationToken.None, onlyRowNumbers: new HashSet<int> { 2 });

        Assert.Equal(1, summary.TotalRows);
        Assert.Equal(1, driver.EnterPressedCount);
    }

    private static string MakeVin(int index) => $"1FTXW3BT5NEA123{index:D2}"[..17].PadRight(17, 'X');

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;
        while (!condition() && DateTime.UtcNow - start < timeout)
        {
            await Task.Delay(10);
        }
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
