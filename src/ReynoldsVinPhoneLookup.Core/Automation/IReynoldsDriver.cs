using ReynoldsVinPhoneLookup.Core.Phone;

namespace ReynoldsVinPhoneLookup.Core.Automation;

/// <summary>
/// Everything the batch runner needs from "Reynolds" to process one VIN. Implemented by
/// <see cref="Mock.MockReynoldsDriver"/> for fully offline development/testing, and by
/// ReynoldsVinPhoneLookup.Windows.WindowsReynoldsDriver against the real application.
///
/// A driver implementation must never write anything back into Reynolds other than the VIN
/// search value itself — it only reads the customer/phone information it finds.
/// </summary>
public interface IReynoldsDriver
{
    /// <summary>True if the Reynolds window is currently the foreground window. Must be checked before any keystroke is sent.</summary>
    Task<bool> IsReynoldsForegroundAsync(CancellationToken cancellationToken);

    /// <summary>Activates the Reynolds window. Does not click or type anything.</summary>
    Task<bool> BringReynoldsToForegroundAsync(CancellationToken cancellationToken);

    /// <summary>Focuses the calibrated VIN field and clears any previous value from it (Ctrl+A, Backspace) — never touches any other field.</summary>
    Task ClearVinFieldAsync(CancellationToken cancellationToken);

    /// <summary>Enters the given VIN into the (already focused, already cleared) VIN field.</summary>
    Task EnterVinAsync(string vin, CancellationToken cancellationToken);

    /// <summary>Presses Enter exactly once to submit the VIN.</summary>
    Task SubmitAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Polls for evidence that the customer/result screen has finished loading, up to <paramref name="timeout"/>.
    /// Returns a failed result (does not throw) when the timeout elapses; <paramref name="cancellationToken"/>
    /// is reserved for user-initiated pause/stop and does throw <see cref="OperationCanceledException"/> so the
    /// batch can react immediately even mid-wait.
    /// </summary>
    Task<ReynoldsWaitResult> WaitForResultAsync(TimeSpan timeout, CancellationToken cancellationToken);

    /// <summary>
    /// Reads the calibrated customer-information region and returns every phone candidate found,
    /// associated with whatever label (Cell/Home/Phone/Work/Unknown) was nearby, plus whether an
    /// unresolved phone label was seen. Read-only.
    /// </summary>
    Task<PhoneScanResult> ReadPhoneRegionAsync(CancellationToken cancellationToken);

    /// <summary>Performs the configured action (if any) to return Reynolds to a state where the VIN field can be cleared again.</summary>
    Task ReturnToSearchAsync(CancellationToken cancellationToken);
}
