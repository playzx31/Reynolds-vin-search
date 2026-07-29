using ClosedXML.Excel;

namespace ReynoldsVinPhoneLookup.Core.Excel;

/// <summary>
/// Reads and writes the input workbook directly (no Excel UI automation). Finds the VIN column
/// by header name (case-insensitive), reuses an existing phone-like column if present, and
/// creates "Phone" / "Lookup Status" / "Lookup Timestamp" columns only if they don't already
/// exist. Never touches any other column, and always appends new columns after the last used one
/// so existing data and formatting are left alone.
/// </summary>
public sealed class ExcelWorkbookService : IDisposable
{
    private static readonly string[] PhoneHeaderSynonyms = { "phone", "phone number", "customer phone" };

    private readonly XLWorkbook _workbook;
    private readonly IXLWorksheet _worksheet;
    private readonly string _path;
    private readonly string _tempSavePath;

    public int VinColumn { get; }
    public int PhoneColumn { get; }
    public int StatusColumn { get; }
    public int TimestampColumn { get; }
    public const int HeaderRow = 1;

    private ExcelWorkbookService(
        string path,
        XLWorkbook workbook,
        IXLWorksheet worksheet,
        int vinColumn,
        int phoneColumn,
        int statusColumn,
        int timestampColumn)
    {
        _path = path;
        _workbook = workbook;
        _worksheet = worksheet;

        var directory = Path.GetDirectoryName(path);
        var tempFileName = $"{Path.GetFileNameWithoutExtension(path)}.saving{Path.GetExtension(path)}";
        _tempSavePath = string.IsNullOrEmpty(directory) ? tempFileName : Path.Combine(directory, tempFileName);

        VinColumn = vinColumn;
        PhoneColumn = phoneColumn;
        StatusColumn = statusColumn;
        TimestampColumn = timestampColumn;
    }

    public static ExcelWorkbookService Open(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Spreadsheet not found: {path}", path);
        }

        var workbook = new XLWorkbook(path);
        var worksheet = workbook.Worksheets.First();
        var lastUsedColumn = worksheet.LastColumnUsed()?.ColumnNumber() ?? 0;

        var vinColumn = FindColumn(worksheet, lastUsedColumn,
            header => string.Equals(header.Trim(), "vin", StringComparison.OrdinalIgnoreCase));
        if (vinColumn is null)
        {
            throw new InvalidOperationException(
                "No 'VIN' column header was found on row 1 of the first worksheet. " +
                "Add a header named VIN to the column containing vehicle VINs.");
        }

        var nextColumn = lastUsedColumn + 1;

        var phoneColumn = FindColumn(worksheet, lastUsedColumn,
                              header => PhoneHeaderSynonyms.Contains(header.Trim().ToLowerInvariant()))
                          ?? CreateColumn(worksheet, ref nextColumn, "Phone");

        var statusColumn = FindColumn(worksheet, lastUsedColumn,
                                header => string.Equals(header.Trim(), "lookup status", StringComparison.OrdinalIgnoreCase))
                            ?? CreateColumn(worksheet, ref nextColumn, "Lookup Status");

        var timestampColumn = FindColumn(worksheet, lastUsedColumn,
                                   header => string.Equals(header.Trim(), "lookup timestamp", StringComparison.OrdinalIgnoreCase))
                               ?? CreateColumn(worksheet, ref nextColumn, "Lookup Timestamp");

        return new ExcelWorkbookService(path, workbook, worksheet, vinColumn.Value, phoneColumn, statusColumn, timestampColumn);
    }

    private static int? FindColumn(IXLWorksheet worksheet, int lastUsedColumn, Func<string, bool> headerMatches)
    {
        for (var c = 1; c <= lastUsedColumn; c++)
        {
            var cell = worksheet.Cell(HeaderRow, c);
            if (cell.IsEmpty())
            {
                continue;
            }

            if (headerMatches(cell.GetString()))
            {
                return c;
            }
        }

        return null;
    }

    private static int CreateColumn(IXLWorksheet worksheet, ref int nextColumn, string header)
    {
        var column = nextColumn;
        worksheet.Cell(HeaderRow, column).Value = header;
        nextColumn++;
        return column;
    }

    /// <summary>
    /// All data rows (below the header) with a non-blank VIN cell, in row order.
    /// Rows with a blank VIN cell are skipped entirely (not returned) rather than treated as
    /// invalid, since a blank row is not a malformed VIN.
    /// </summary>
    public IReadOnlyList<RowRecord> GetRows()
    {
        var lastRow = _worksheet.LastRowUsed()?.RowNumber() ?? HeaderRow;
        var rows = new List<RowRecord>();

        for (var r = HeaderRow + 1; r <= lastRow; r++)
        {
            var vinCell = _worksheet.Cell(r, VinColumn);
            var rawVin = vinCell.IsEmpty() ? string.Empty : vinCell.GetString().Trim();
            if (rawVin.Length == 0)
            {
                continue;
            }

            var phoneCell = _worksheet.Cell(r, PhoneColumn);
            var phone = phoneCell.IsEmpty() ? null : phoneCell.GetString().Trim();

            var statusCell = _worksheet.Cell(r, StatusColumn);
            var status = LookupStatusExtensions.ParseCellText(statusCell.IsEmpty() ? null : statusCell.GetString());

            var timestampCell = _worksheet.Cell(r, TimestampColumn);
            DateTime? timestamp = null;
            if (!timestampCell.IsEmpty() && DateTime.TryParse(timestampCell.GetString(), out var parsed))
            {
                timestamp = parsed;
            }

            rows.Add(new RowRecord(r, rawVin, phone, status, timestamp));
        }

        return rows;
    }

    /// <summary>
    /// Writes the outcome of processing one row. Only touches the Phone/Lookup Status/Lookup
    /// Timestamp cells for that row — the VIN cell and every other column are left untouched.
    /// Does not save; call <see cref="Save"/> after (the caller decides how often).
    /// </summary>
    public void SetResult(int rowNumber, string? phoneDigits, LookupStatus status, DateTime timestampUtc)
    {
        _worksheet.Cell(rowNumber, PhoneColumn).Value = phoneDigits ?? string.Empty;
        _worksheet.Cell(rowNumber, StatusColumn).Value = status.ToCellText();
        _worksheet.Cell(rowNumber, TimestampColumn).Value = timestampUtc.ToString("yyyy-MM-dd HH:mm:ss");
    }

    /// <summary>
    /// Saves to a temp file next to the workbook and then copies it into place, so a crash
    /// mid-write cannot corrupt or truncate the existing spreadsheet. The temp file path is
    /// stable for the lifetime of this instance (rather than freshly named on every call)
    /// because ClosedXML keeps writing subsequent saves relative to whatever path it last
    /// saved to, and needs that file to still exist.
    /// </summary>
    public void Save()
    {
        _workbook.SaveAs(_tempSavePath);
        File.Copy(_tempSavePath, _path, overwrite: true);
    }

    public void Dispose()
    {
        _workbook.Dispose();

        if (File.Exists(_tempSavePath))
        {
            File.Delete(_tempSavePath);
        }
    }
}
