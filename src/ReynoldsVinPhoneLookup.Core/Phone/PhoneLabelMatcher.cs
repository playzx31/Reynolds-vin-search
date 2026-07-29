using System.Text.RegularExpressions;

namespace ReynoldsVinPhoneLookup.Core.Phone;

/// <summary>
/// Finds phone-number candidates in a set of recognized text blocks by locating phone-related
/// labels (PH, Phone, Phone Number, Home Phone, Cell/Mobile [Phone], Work Phone — case-insensitive)
/// and associating them with a nearby value that normalizes to a valid 10-digit phone number.
///
/// Never returns a bare digit sequence as a candidate unless it has been through this label
/// search; unlabeled-but-valid-looking numbers are still reported (as <see cref="PhoneType.Unknown"/>)
/// so the caller can use them only when nothing else is available, per spec.
/// </summary>
public static partial class PhoneLabelMatcher
{
    // Order matters: more specific two-word phrases are checked before their bare counterparts.
    private static readonly (Regex Pattern, PhoneType Type)[] LabelRules =
    {
        (HomePhoneRegex(), PhoneType.Home),
        (WorkPhoneRegex(), PhoneType.Work),
        (CellPhoneRegex(), PhoneType.Cell),
        (MobilePhoneRegex(), PhoneType.Cell),
        (CellRegex(), PhoneType.Cell),
        (MobileRegex(), PhoneType.Cell),
        (PhoneNumberRegex(), PhoneType.Phone),
        (PhoneRegex(), PhoneType.Phone),
        (PhAbbreviationRegex(), PhoneType.Phone),
    };

    [GeneratedRegex(@"\bhome\s*phone\b", RegexOptions.IgnoreCase)]
    private static partial Regex HomePhoneRegex();

    [GeneratedRegex(@"\bwork\s*phone\b", RegexOptions.IgnoreCase)]
    private static partial Regex WorkPhoneRegex();

    [GeneratedRegex(@"\bcell\s*phone\b", RegexOptions.IgnoreCase)]
    private static partial Regex CellPhoneRegex();

    [GeneratedRegex(@"\bmobile\s*phone\b", RegexOptions.IgnoreCase)]
    private static partial Regex MobilePhoneRegex();

    [GeneratedRegex(@"\bcell\b", RegexOptions.IgnoreCase)]
    private static partial Regex CellRegex();

    [GeneratedRegex(@"\bmobile\b", RegexOptions.IgnoreCase)]
    private static partial Regex MobileRegex();

    [GeneratedRegex(@"\bphone\s*number\b", RegexOptions.IgnoreCase)]
    private static partial Regex PhoneNumberRegex();

    [GeneratedRegex(@"\bphone\b", RegexOptions.IgnoreCase)]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"\bph\b", RegexOptions.IgnoreCase)]
    private static partial Regex PhAbbreviationRegex();

    private static bool TryMatchLabel(string text, out PhoneType type, out int matchEnd)
    {
        foreach (var (pattern, ruleType) in LabelRules)
        {
            var match = pattern.Match(text);
            if (match.Success)
            {
                type = ruleType;
                matchEnd = match.Index + match.Length;
                return true;
            }
        }

        type = PhoneType.Unknown;
        matchEnd = -1;
        return false;
    }

    /// <summary>
    /// Finds all phone candidates across the given text blocks, associating labels with values
    /// either inline within one block ("Home Phone: 586-555-1234") or spatially across two blocks
    /// (a label block and the nearest value block on the same row or immediately below it).
    /// </summary>
    public static PhoneScanResult Scan(IReadOnlyList<TextBlock> blocks)
    {
        var candidates = new List<PhoneCandidate>();
        var consumedAsValue = new HashSet<int>();
        var labelOnlyBlocks = new List<(int Index, TextBlock Block, PhoneType Type)>();

        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            if (!TryMatchLabel(block.Text, out var type, out var matchEnd))
            {
                continue;
            }

            var remainder = block.Text[matchEnd..].TrimStart(':', ' ', '-', '\t', '.');
            if (remainder.Length > 0 && PhoneNormalizer.TryNormalize(remainder, out var inlineDigits))
            {
                candidates.Add(new PhoneCandidate(type, inlineDigits!, block.Confidence, block));
                consumedAsValue.Add(i);
            }
            else
            {
                labelOnlyBlocks.Add((i, block, type));
            }
        }

        var unresolvedLabel = false;

        foreach (var (labelIndex, labelBlock, type) in labelOnlyBlocks)
        {
            var bestIndex = -1;
            var bestDistance = double.MaxValue;

            for (var k = 0; k < blocks.Count; k++)
            {
                if (k == labelIndex || consumedAsValue.Contains(k))
                {
                    continue;
                }

                var valueBlock = blocks[k];
                if (TryMatchLabel(valueBlock.Text, out _, out _))
                {
                    continue;
                }

                if (!PhoneNormalizer.TryNormalize(valueBlock.Text, out _))
                {
                    continue;
                }

                if (!IsSpatiallyAssociated(labelBlock.BoundingBox, valueBlock.BoundingBox))
                {
                    continue;
                }

                var distance = labelBlock.BoundingBox.CenterDistanceTo(valueBlock.BoundingBox);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = k;
                }
            }

            if (bestIndex >= 0)
            {
                var valueBlock = blocks[bestIndex];
                PhoneNormalizer.TryNormalize(valueBlock.Text, out var digits);
                candidates.Add(new PhoneCandidate(type, digits!, Math.Min(labelBlock.Confidence, valueBlock.Confidence), valueBlock));
                consumedAsValue.Add(bestIndex);
            }
            else
            {
                unresolvedLabel = true;
            }
        }

        for (var i = 0; i < blocks.Count; i++)
        {
            if (consumedAsValue.Contains(i))
            {
                continue;
            }

            var block = blocks[i];
            if (TryMatchLabel(block.Text, out _, out _))
            {
                continue;
            }

            if (PhoneNormalizer.TryNormalize(block.Text, out var digits))
            {
                candidates.Add(new PhoneCandidate(PhoneType.Unknown, digits!, block.Confidence, block));
            }
        }

        return new PhoneScanResult(candidates, unresolvedLabel);
    }

    private static bool IsSpatiallyAssociated(TextRect label, TextRect value)
    {
        var sameRow = label.VerticalOverlapRatio(value) > 0.4 && value.CenterX > label.CenterX;

        var verticalGap = value.Y - label.Bottom;
        var below = verticalGap >= -1 && verticalGap < label.Height * 3
                                       && label.HorizontalOverlapRatio(value) > 0.2;

        return sameRow || below;
    }
}
