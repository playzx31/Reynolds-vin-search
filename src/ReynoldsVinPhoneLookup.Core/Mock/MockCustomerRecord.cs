using ReynoldsVinPhoneLookup.Core.Phone;

namespace ReynoldsVinPhoneLookup.Core.Mock;

/// <summary>
/// One synthetic "Reynolds customer screen" used by <see cref="MockReynoldsDriver"/>, so the
/// entire application can be exercised end-to-end without real Reynolds access.
/// </summary>
public sealed class MockCustomerRecord
{
    /// <summary>Phone fields as they would appear on screen: (label type, raw displayed text).</summary>
    public List<(PhoneType Type, string RawText)> PhoneFields { get; init; } = new();

    /// <summary>When true, the result screen never becomes ready — simulates a Reynolds/network hang.</summary>
    public bool SimulateTimeout { get; init; }

    /// <summary>When true, phone text is returned with very low OCR confidence and garbled digits, simulating an unreadable screen.</summary>
    public bool SimulateLowConfidenceOcr { get; init; }

    public static MockCustomerRecord NoPhone() => new();

    public static MockCustomerRecord WithPhone(PhoneType type, string rawText) => new()
    {
        PhoneFields = { (type, rawText) },
    };

    public static MockCustomerRecord WithPhones(params (PhoneType Type, string RawText)[] phones) => new()
    {
        PhoneFields = phones.ToList(),
    };

    public static MockCustomerRecord Timeout() => new() { SimulateTimeout = true };

    public static MockCustomerRecord LowConfidence(string garbledText) => new()
    {
        PhoneFields = { (PhoneType.Phone, garbledText) },
        SimulateLowConfidenceOcr = true,
    };
}
