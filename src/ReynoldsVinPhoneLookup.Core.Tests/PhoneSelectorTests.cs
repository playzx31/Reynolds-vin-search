using ReynoldsVinPhoneLookup.Core.Phone;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

public class PhoneSelectorTests
{
    private static PhoneCandidate Candidate(PhoneType type, string digits, double confidence = 95) =>
        new(type, digits, confidence, new TextBlock(digits, new TextRect(0, 0, 100, 20), confidence));

    [Fact]
    public void SelectBest_ReturnsNullWhenNoCandidates()
    {
        Assert.Null(PhoneSelector.SelectBest(Array.Empty<PhoneCandidate>()));
    }

    [Fact]
    public void SelectBest_ReturnsSoleCandidateRegardlessOfType()
    {
        var only = Candidate(PhoneType.Work, "5865551234");
        var best = PhoneSelector.SelectBest(new[] { only });
        Assert.Equal(only, best);
    }

    [Fact]
    public void SelectBest_PrefersCellOverHomePhoneOverWork()
    {
        var candidates = new[]
        {
            Candidate(PhoneType.Work, "5865555555"),
            Candidate(PhoneType.Home, "5865554444"),
            Candidate(PhoneType.Cell, "5865553333"),
        };

        var best = PhoneSelector.SelectBest(candidates);

        Assert.Equal(PhoneType.Cell, best!.Value.Type);
        Assert.Equal("5865553333", best.Value.Digits);
    }

    [Fact]
    public void SelectBest_PrefersHomeOverGenericPhone()
    {
        var candidates = new[]
        {
            Candidate(PhoneType.Phone, "5865551111"),
            Candidate(PhoneType.Home, "5865552222"),
        };

        var best = PhoneSelector.SelectBest(candidates);

        Assert.Equal(PhoneType.Home, best!.Value.Type);
    }

    [Fact]
    public void SelectBest_PrefersGenericPhoneOverWork()
    {
        var candidates = new[]
        {
            Candidate(PhoneType.Work, "5865551111"),
            Candidate(PhoneType.Phone, "5865552222"),
        };

        var best = PhoneSelector.SelectBest(candidates);

        Assert.Equal(PhoneType.Phone, best!.Value.Type);
    }

    [Fact]
    public void SelectBest_UsesFirstEncounteredWhenTypesAreAmbiguous()
    {
        var first = Candidate(PhoneType.Unknown, "5865551111");
        var second = Candidate(PhoneType.Unknown, "5865552222");

        var best = PhoneSelector.SelectBest(new[] { first, second });

        Assert.Equal(first, best);
    }

    [Fact]
    public void SelectBest_PrefersAnyLabeledTypeOverUnknown()
    {
        var unknown = Candidate(PhoneType.Unknown, "5865551111");
        var work = Candidate(PhoneType.Work, "5865552222");

        var best = PhoneSelector.SelectBest(new[] { unknown, work });

        Assert.Equal(PhoneType.Work, best!.Value.Type);
    }
}
