using ReynoldsVinPhoneLookup.Core.Vin;
using Xunit;

namespace ReynoldsVinPhoneLookup.Core.Tests;

public class VinValidatorTests
{
    [Fact]
    public void Normalize_TrimsAndUppercases()
    {
        Assert.Equal("1FTXW3BT5NEA1234X", VinValidator.Normalize("  1ftxw3bt5nea1234x  "));
    }

    [Fact]
    public void Normalize_NullReturnsEmpty()
    {
        Assert.Equal(string.Empty, VinValidator.Normalize(null));
    }

    [Theory]
    [InlineData("1FTXW3BT5NEA1234X")] // 17 chars, valid charset
    [InlineData("3FA6P0H74ER123456")]
    public void IsValid_AcceptsWellFormed17CharVins(string vin)
    {
        Assert.True(VinValidator.IsValid(vin));
    }

    [Fact]
    public void IsValid_AcceptsLowercaseAndTrimsWhitespace()
    {
        Assert.True(VinValidator.IsValid("  1ftxw3bt5nea1234x  "));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void IsValid_RejectsBlank(string? vin)
    {
        Assert.False(VinValidator.IsValid(vin));
    }

    [Theory]
    [InlineData("1FTXW3BT5NEA123")] // too short
    [InlineData("1FTXW3BT5NEA1234XYZ")] // too long
    public void IsValid_RejectsWrongLength(string vin)
    {
        Assert.False(VinValidator.IsValid(vin));
    }

    [Theory]
    [InlineData("1FTXW3BT5NEAI234X")] // contains I
    [InlineData("1FTXW3BT5NEAO234X")] // contains O
    [InlineData("1FTXW3BT5NEAQ234X")] // contains Q
    public void IsValid_RejectsIsoExcludedLetters(string vin)
    {
        Assert.False(VinValidator.IsValid(vin));
    }

    [Fact]
    public void IsValid_RejectsVinLookingLikeStockOrRoNumber()
    {
        Assert.False(VinValidator.IsValid("RO-2024-000123"));
        Assert.False(VinValidator.IsValid("STOCK12345"));
    }
}
