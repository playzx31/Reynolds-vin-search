namespace ReynoldsVinPhoneLookup.Core.Automation;

public sealed record ReynoldsWaitResult(bool ResultScreenDetected, TimeSpan Elapsed, string Reason);
