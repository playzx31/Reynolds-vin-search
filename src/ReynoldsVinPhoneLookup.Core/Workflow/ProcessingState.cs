namespace ReynoldsVinPhoneLookup.Core.Workflow;

/// <summary>
/// Explicit states for the per-VIN lifecycle plus the whole-batch lifecycle, so progress,
/// pausing, and error recovery are simple to reason about instead of one fragile script.
/// </summary>
public enum ProcessingState
{
    Idle,
    ReadingVin,
    FocusingReynolds,
    EnteringVin,
    WaitingForResult,
    ReadingPhone,
    ValidatingPhone,
    WritingExcel,
    ReturningToSearch,
    NextRow,
    Paused,
    Error,
    Complete,
}
