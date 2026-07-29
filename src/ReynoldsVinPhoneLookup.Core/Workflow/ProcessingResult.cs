using ReynoldsVinPhoneLookup.Core.Excel;
using ReynoldsVinPhoneLookup.Core.Phone;

namespace ReynoldsVinPhoneLookup.Core.Workflow;

public sealed record ProcessingResult(
    int RowNumber,
    string Vin,
    LookupStatus Status,
    string? PhoneDigits,
    PhoneType? PhoneType,
    double? Confidence,
    string Message,
    TimeSpan Duration);
