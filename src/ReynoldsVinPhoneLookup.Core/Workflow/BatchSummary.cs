namespace ReynoldsVinPhoneLookup.Core.Workflow;

/// <summary>Completion summary shown to the user at the end of a run (or a Test Current VIN batch of one).</summary>
public sealed class BatchSummary
{
    public int TotalRows { get; set; }
    public int PhoneFound { get; set; }
    public int NoPhoneFound { get; set; }
    public int InvalidVin { get; set; }
    public int OcrUncertain { get; set; }
    public int LookupErrors { get; set; }
    public int SkippedAlreadyComplete { get; set; }
    public TimeSpan Elapsed { get; set; }

    /// <summary>Rows that reached a clean, non-error outcome (a phone number, or confirmed no phone).</summary>
    public int ProcessedSuccessfully => PhoneFound + NoPhoneFound;

    /// <summary>Rows actually sent to Reynolds this run (excludes rows skipped because already complete).</summary>
    public int Attempted => TotalRows - SkippedAlreadyComplete;
}
