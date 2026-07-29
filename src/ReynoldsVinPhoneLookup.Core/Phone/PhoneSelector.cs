namespace ReynoldsVinPhoneLookup.Core.Phone;

/// <summary>
/// Chooses the single best phone candidate from everything found on the customer screen,
/// using the priority: Cell/Mobile &gt; Home Phone &gt; Phone/PH &gt; Work Phone. When several
/// candidates share the best available type, the first in reading order (document order) wins.
/// An <see cref="PhoneType.Unknown"/> candidate (no associated label) is only used when it is
/// the sole candidate found.
/// </summary>
public static class PhoneSelector
{
    public static PhoneCandidate? SelectBest(IReadOnlyList<PhoneCandidate> candidates)
    {
        if (candidates.Count == 0)
        {
            return null;
        }

        if (candidates.Count == 1)
        {
            return candidates[0];
        }

        var labeled = candidates.Where(c => c.Type != PhoneType.Unknown).ToList();
        if (labeled.Count == 0)
        {
            // Multiple values seen but none carried a recognizable label: use the first
            // clearly valid one encountered, per spec.
            return candidates[0];
        }

        var bestType = labeled.Min(c => c.Type);
        return labeled.First(c => c.Type == bestType);
    }
}
