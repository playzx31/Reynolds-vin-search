using ReynoldsVinPhoneLookup.Core.Phone;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

public class PhoneLabelMatcherTests
{
    private static TextBlock Block(string text, double x, double y, double w = 100, double h = 20, double confidence = 95) =>
        new(text, new TextRect(x, y, w, h), confidence);

    [Fact]
    public void Scan_FindsInlineLabelColonValueInSingleBlock()
    {
        var blocks = new[] { Block("Home Phone: 586-555-1234", 0, 0) };

        var result = PhoneLabelMatcher.Scan(blocks);

        var candidate = Assert.Single(result.Candidates);
        Assert.Equal(PhoneType.Home, candidate.Type);
        Assert.Equal("5865551234", candidate.Digits);
        Assert.False(result.HasUnresolvedLabel);
    }

    [Fact]
    public void Scan_AssociatesLabelWithValueToTheRightOnSameRow()
    {
        var blocks = new[]
        {
            Block("Cell", 0, 100, w: 60),
            Block("586-555-9876", 120, 100),
        };

        var result = PhoneLabelMatcher.Scan(blocks);

        var candidate = Assert.Single(result.Candidates);
        Assert.Equal(PhoneType.Cell, candidate.Type);
        Assert.Equal("5865559876", candidate.Digits);
    }

    [Fact]
    public void Scan_AssociatesLabelWithValueDirectlyBelow()
    {
        var blocks = new[]
        {
            Block("Work Phone", 0, 0, w: 90),
            Block("586-555-4321", 0, 22),
        };

        var result = PhoneLabelMatcher.Scan(blocks);

        var candidate = Assert.Single(result.Candidates);
        Assert.Equal(PhoneType.Work, candidate.Type);
        Assert.Equal("5865554321", candidate.Digits);
    }

    [Fact]
    public void Scan_RecognizesBarePhAbbreviation()
    {
        var blocks = new[] { Block("PH: 586-555-1111", 0, 0) };

        var result = PhoneLabelMatcher.Scan(blocks);

        var candidate = Assert.Single(result.Candidates);
        Assert.Equal(PhoneType.Phone, candidate.Type);
    }

    [Fact]
    public void Scan_LabelIsCaseInsensitive()
    {
        var blocks = new[] { Block("CELL PHONE: 586-555-2222", 0, 0) };

        var result = PhoneLabelMatcher.Scan(blocks);

        Assert.Equal(PhoneType.Cell, Assert.Single(result.Candidates).Type);
    }

    [Fact]
    public void Scan_DoesNotTreatHomeAddressAsPhoneLabel()
    {
        // Bare "home" (without "phone") must not be treated as a phone label — it could be "Home Address".
        var blocks = new[]
        {
            Block("Home Address", 0, 0, w: 90),
            Block("123 Main St", 0, 22),
        };

        var result = PhoneLabelMatcher.Scan(blocks);

        Assert.Empty(result.Candidates);
        Assert.False(result.HasUnresolvedLabel);
    }

    [Fact]
    public void Scan_LabelWithoutResolvableValueReportsUnresolvedLabel()
    {
        var blocks = new[]
        {
            Block("Home Phone", 0, 0, w: 90),
            Block("N/A", 120, 0),
        };

        var result = PhoneLabelMatcher.Scan(blocks);

        Assert.Empty(result.Candidates);
        Assert.True(result.HasUnresolvedLabel);
    }

    [Fact]
    public void Scan_IgnoresUnrelatedNumbersLikeZipOrStockNumber()
    {
        var blocks = new[]
        {
            Block("Zip: 48154", 0, 0),
            Block("Stock #: 900123456", 0, 22),
        };

        var result = PhoneLabelMatcher.Scan(blocks);

        Assert.Empty(result.Candidates);
    }

    [Fact]
    public void Scan_UnlabeledValidNumberIsReportedAsUnknownType()
    {
        var blocks = new[] { Block("586-555-7777", 0, 0) };

        var result = PhoneLabelMatcher.Scan(blocks);

        var candidate = Assert.Single(result.Candidates);
        Assert.Equal(PhoneType.Unknown, candidate.Type);
    }

    [Fact]
    public void Scan_MultipleLabeledPhonesAreAllReturnedForSelectorToChooseFrom()
    {
        var blocks = new[]
        {
            Block("Cell", 0, 0, w: 60),
            Block("586-555-4444", 120, 0),
            Block("Home Phone", 0, 30, w: 90),
            Block("586-555-5555", 120, 30),
        };

        var result = PhoneLabelMatcher.Scan(blocks);

        Assert.Equal(2, result.Candidates.Count);
        Assert.Contains(result.Candidates, c => c.Type == PhoneType.Cell && c.Digits == "5865554444");
        Assert.Contains(result.Candidates, c => c.Type == PhoneType.Home && c.Digits == "5865555555");
    }
}
