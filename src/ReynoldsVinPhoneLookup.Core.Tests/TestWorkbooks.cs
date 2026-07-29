using ClosedXML.Excel;

namespace ReynoldsVinPhoneLookup.Core.Tests;

/// <summary>Builds small throwaway .xlsx files in the OS temp directory for tests.</summary>
internal static class TestWorkbooks
{
    public static string CreateTempPath()
    {
        return Path.Combine(Path.GetTempPath(), $"reynolds-vin-test-{Guid.NewGuid():N}.xlsx");
    }

    /// <summary>
    /// Creates a workbook with the given header row and data rows (row 2+), all on "Sheet1".
    /// </summary>
    public static string Create(string[] headers, IEnumerable<string?[]> dataRows)
    {
        var path = CreateTempPath();
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Sheet1");

        for (var c = 0; c < headers.Length; c++)
        {
            worksheet.Cell(1, c + 1).Value = headers[c];
        }

        var r = 2;
        foreach (var row in dataRows)
        {
            for (var c = 0; c < row.Length; c++)
            {
                if (row[c] is not null)
                {
                    worksheet.Cell(r, c + 1).Value = row[c];
                }
            }

            r++;
        }

        workbook.SaveAs(path);
        return path;
    }
}
