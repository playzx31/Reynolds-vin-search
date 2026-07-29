using ReynoldsVinPhoneLookup.Core.Mock;
using ReynoldsVinPhoneLookup.Core.Phone;

namespace ReynoldsVinPhoneLookup.App.Services;

/// <summary>
/// A small built-in mock "Reynolds" customer set so "Use Mock Reynolds" is useful straight out
/// of the box. VINs in your own spreadsheet that aren't in this list simply come back NO PHONE
/// in mock mode — that still exercises the full Excel/state-machine/dashboard pipeline, just
/// without a phone match. To see FOUND results, add one of the VINs below to a test spreadsheet.
/// </summary>
public static class DemoCustomers
{
    public static IReadOnlyDictionary<string, MockCustomerRecord> Sample { get; } = new Dictionary<string, MockCustomerRecord>
    {
        ["1FTXW3BT5NEA1234X"] = MockCustomerRecord.WithPhone(PhoneType.Cell, "586-555-1111"),
        ["3FA6P0H74ER123456"] = MockCustomerRecord.WithPhones((PhoneType.Cell, "586-555-2222"), (PhoneType.Home, "586-555-3333")),
        ["1G1ZD5ST0JF123456"] = MockCustomerRecord.WithPhone(PhoneType.Home, "586-555-4444"),
        ["2T1BURHE0JC123456"] = MockCustomerRecord.NoPhone(),
        ["1HGCV1F34JA123456"] = MockCustomerRecord.Timeout(),
    };
}
