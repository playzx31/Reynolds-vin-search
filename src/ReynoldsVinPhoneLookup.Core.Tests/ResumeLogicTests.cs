using ReynoldsVinPhoneLookup.Core.Excel;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

public class ResumeLogicTests
{
    [Theory]
    [InlineData(LookupStatus.Found)]
    [InlineData(LookupStatus.NoPhone)]
    [InlineData(LookupStatus.InvalidVin)]
    public void IsComplete_TrueForTerminalStatuses(LookupStatus status)
    {
        var row = new RowRecord(2, "1FTXW3BT5NEA1234X", null, status, null);
        Assert.True(row.IsComplete());
    }

    [Theory]
    [InlineData(LookupStatus.Pending)]
    [InlineData(LookupStatus.LookupError)]
    [InlineData(LookupStatus.OcrUncertain)]
    public void IsComplete_FalseForRetryableStatusesWithNoPhoneOnFile(LookupStatus status)
    {
        var row = new RowRecord(2, "1FTXW3BT5NEA1234X", null, status, null);
        Assert.False(row.IsComplete());
    }

    [Fact]
    public void IsComplete_TrueWhenPhoneAlreadyPresentEvenWithoutStatusColumn()
    {
        // Spreadsheets that already had phone numbers filled in by hand, before this tool
        // ever added a status column, should not be re-looked-up.
        var row = new RowRecord(2, "1FTXW3BT5NEA1234X", "5865551234", null, null);
        Assert.True(row.IsComplete());
    }

    [Fact]
    public void IsComplete_FalseWhenPhoneCellHasGarbageAndNoTerminalStatus()
    {
        var row = new RowRecord(2, "1FTXW3BT5NEA1234X", "n/a", LookupStatus.Pending, null);
        Assert.False(row.IsComplete());
    }

    [Fact]
    public void IsComplete_FalseWhenBlank()
    {
        var row = new RowRecord(2, "1FTXW3BT5NEA1234X", null, null, null);
        Assert.False(row.IsComplete());
    }
}
