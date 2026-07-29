namespace ReynoldsVinPhoneLookup.Core.Phone;

/// <summary>
/// Phone types in priority order for selection: Cell/Mobile, then Home, then generic Phone/PH,
/// then Work, then Unknown (a valid-looking number with no associated label — lowest priority).
/// </summary>
public enum PhoneType
{
    Cell = 0,
    Home = 1,
    Phone = 2,
    Work = 3,
    Unknown = 4,
}
