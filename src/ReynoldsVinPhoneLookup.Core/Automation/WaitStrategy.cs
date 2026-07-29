namespace ReynoldsVinPhoneLookup.Core.Automation;

/// <summary>
/// How the driver decides the Reynolds customer/result screen has finished loading after Enter
/// is pressed, before it attempts to read a phone number. Configurable per spec, since the real
/// Reynolds behavior is unknown until calibrated at the dealership.
/// </summary>
public enum WaitStrategy
{
    /// <summary>Poll the customer-info region and consider it "loaded" once pixels stop changing between polls.</summary>
    RegionStopsChanging,

    /// <summary>Poll the customer-info region (OCR/UIA text) until <see cref="CalibrationProfile.AnchorText"/> appears.</summary>
    AnchorTextAppears,

    /// <summary>Poll until at least one recognizable phone label is found in the customer-info region.</summary>
    PhoneLabelAppears,
}
