using ReynoldsVinPhoneLookup.Core.Phone;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

public class PhoneNormalizerTests
{
    [Theory]
    [InlineData("(586) 555-1234", "5865551234")]
    [InlineData("586-555-1234", "5865551234")]
    [InlineData("586 555 1234", "5865551234")]
    [InlineData("5865551234", "5865551234")]
    [InlineData("+1 586-555-1234", "5865551234")]
    [InlineData("1-586-555-1234", "5865551234")]
    [InlineData("1 (586) 555-1234", "5865551234")]
    [InlineData("586.555.1234", "5865551234")]
    public void TryNormalize_ProducesExactly10Digits(string raw, string expected)
    {
        Assert.True(PhoneNormalizer.TryNormalize(raw, out var digits));
        Assert.Equal(expected, digits);
        Assert.Equal(10, digits!.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void TryNormalize_RejectsBlank(string? raw)
    {
        Assert.False(PhoneNormalizer.TryNormalize(raw, out var digits));
        Assert.Null(digits);
    }

    [Fact]
    public void TryNormalize_RejectsVinLookingValue()
    {
        Assert.False(PhoneNormalizer.TryNormalize("1FTXW3BT5NEA1234X", out _));
    }

    [Fact]
    public void TryNormalize_RejectsZipCode()
    {
        Assert.False(PhoneNormalizer.TryNormalize("48154", out _));
    }

    [Fact]
    public void TryNormalize_RejectsDateLookingValue()
    {
        // 07/29/2026 -> digits "07292026" (8 digits) does not resolve to 10.
        Assert.False(PhoneNormalizer.TryNormalize("07/29/2026", out _));
    }

    [Fact]
    public void TryNormalize_RejectsTooFewDigits()
    {
        Assert.False(PhoneNormalizer.TryNormalize("555-1234", out _));
    }

    [Fact]
    public void TryNormalize_RejectsTooManyDigitsEvenWithCountryCode()
    {
        Assert.False(PhoneNormalizer.TryNormalize("+44 586 555 1234 99", out _));
    }

    [Fact]
    public void TryNormalize_RejectsAreaCodeStartingWithZeroOrOne()
    {
        Assert.False(PhoneNormalizer.TryNormalize("086-555-1234", out _));
        Assert.False(PhoneNormalizer.TryNormalize("186-555-1234", out _));
    }

    [Fact]
    public void FormatForDisplay_AddsDashesForLogging()
    {
        Assert.Equal("586-555-1234", PhoneNormalizer.FormatForDisplay("5865551234"));
    }
}
