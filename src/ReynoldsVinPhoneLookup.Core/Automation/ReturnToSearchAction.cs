namespace ReynoldsVinPhoneLookup.Core.Automation;

public enum ReturnToSearchActionType
{
    /// <summary>The VIN field remains available/focused after a lookup; no action needed.</summary>
    None,

    /// <summary>Send a single key press (e.g. "ESCAPE", "F5") to return to the search screen.</summary>
    KeyPress,

    /// <summary>Click at a window-relative position to return to the search screen.</summary>
    Click,
}

/// <summary>
/// What, if anything, must be done to get Reynolds from the customer-information screen back
/// to a state where the VIN field can be cleared and a new VIN entered. Configured during
/// calibration since this is not knowable without the real Reynolds screens.
/// </summary>
public sealed record ReturnToSearchAction(ReturnToSearchActionType Type, string? Key = null, RelativePoint? ClickPosition = null)
{
    public static ReturnToSearchAction NoActionNeeded() => new(ReturnToSearchActionType.None);

    public static ReturnToSearchAction PressKey(string key) => new(ReturnToSearchActionType.KeyPress, Key: key);

    public static ReturnToSearchAction ClickAt(RelativePoint position) => new(ReturnToSearchActionType.Click, ClickPosition: position);
}
