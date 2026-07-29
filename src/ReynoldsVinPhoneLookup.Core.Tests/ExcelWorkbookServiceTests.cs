using ClosedXML.Excel;
using ReynoldsVinPhoneLookup.Core.Excel;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

public class ExcelWorkbookServiceTests : IDisposable
{
    private readonly List<string> _tempFiles = new();

    private string NewWorkbook(string[] headers, IEnumerable<string?[]> rows)
    {
        var path = TestWorkbooks.Create(headers, rows);
        _tempFiles.Add(path);
        return path;
    }

    [Theory]
    [InlineData("VIN")]
    [InlineData("Vin")]
    [InlineData("vin")]
    [InlineData("  VIN  ")]
    public void Open_FindsVinColumnCaseInsensitively(string vinHeader)
    {
        var path = NewWorkbook(new[] { vinHeader, "Phone" }, new[] { new[] { "1FTXW3BT5NEA1234X", (string?)null } });

        using var service = ExcelWorkbookService.Open(path);

        Assert.Equal(1, service.VinColumn);
    }

    [Fact]
    public void Open_ThrowsWhenNoVinColumnHeaderExists()
    {
        var path = NewWorkbook(new[] { "Vehicle", "Phone" }, Array.Empty<string?[]>());

        Assert.Throws<InvalidOperationException>(() => ExcelWorkbookService.Open(path));
    }

    [Theory]
    [InlineData("Phone")]
    [InlineData("PHONE")]
    [InlineData("Phone Number")]
    [InlineData("Customer Phone")]
    public void Open_ReusesExistingPhoneColumnInsteadOfCreatingANewOne(string phoneHeader)
    {
        var path = NewWorkbook(new[] { "VIN", phoneHeader, "Notes" }, new[] { new[] { "1FTXW3BT5NEA1234X", (string?)null, "keep me" } });

        using var service = ExcelWorkbookService.Open(path);

        Assert.Equal(2, service.PhoneColumn);
        // No new columns were appended past the original 3.
        Assert.True(service.StatusColumn >= 4);
    }

    [Fact]
    public void Open_CreatesMissingColumnsWithoutDisturbingExistingData()
    {
        var path = NewWorkbook(new[] { "VIN", "Make", "Model" },
            new[] { new[] { "1FTXW3BT5NEA1234X", "Ford", "F-150" } });

        using var service = ExcelWorkbookService.Open(path);
        service.SetResult(2, "5865551234", LookupStatus.Found, new DateTime(2026, 7, 29, 8, 0, 0, DateTimeKind.Utc));
        service.Save();

        using var workbook = new XLWorkbook(path);
        var worksheet = workbook.Worksheets.First();

        // Unrelated columns are untouched.
        Assert.Equal("Ford", worksheet.Cell(2, 2).GetString());
        Assert.Equal("F-150", worksheet.Cell(2, 3).GetString());

        // New columns were appended (not inserted), so headers land at 4/5/6.
        Assert.Equal("Phone", worksheet.Cell(1, 4).GetString());
        Assert.Equal("Lookup Status", worksheet.Cell(1, 5).GetString());
        Assert.Equal("Lookup Timestamp", worksheet.Cell(1, 6).GetString());
        Assert.Equal("5865551234", worksheet.Cell(2, 4).GetString());
        Assert.Equal("FOUND", worksheet.Cell(2, 5).GetString());
    }

    [Fact]
    public void GetRows_SkipsBlankVinRowsButKeepsRowNumbers()
    {
        var path = NewWorkbook(new[] { "VIN", "Phone" }, new[]
        {
            new[] { "1FTXW3BT5NEA1234X", (string?)null },
            new[] { "", (string?)null },
            new[] { "3FA6P0H74ER123456", (string?)null },
        });

        using var service = ExcelWorkbookService.Open(path);
        var rows = service.GetRows();

        Assert.Equal(2, rows.Count);
        Assert.Equal(2, rows[0].RowNumber);
        Assert.Equal(4, rows[1].RowNumber);
    }

    [Fact]
    public void SetResultAndSave_PersistsAcrossReopen()
    {
        var path = NewWorkbook(new[] { "VIN", "Phone" }, new[] { new[] { "1FTXW3BT5NEA1234X", (string?)null } });

        using (var service = ExcelWorkbookService.Open(path))
        {
            service.SetResult(2, "5865551234", LookupStatus.Found, new DateTime(2026, 7, 29, 8, 0, 0, DateTimeKind.Utc));
            service.Save();
        }

        using var reopened = ExcelWorkbookService.Open(path);
        var row = Assert.Single(reopened.GetRows());
        Assert.Equal("5865551234", row.Phone);
        Assert.Equal(LookupStatus.Found, row.Status);
        Assert.NotNull(row.Timestamp);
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
