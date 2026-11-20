using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The check of the payment methods setting.
/// </summary>
public sealed class FlutterwavePaymentOptionsTests
{
    /// <summary>
    /// An empty or blank setting is valid and leaves the choice to Flutterwave.
    /// </summary>
    /// <param name="raw">The setting value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryNormalize_WithAnEmptySetting_IsValidAndHoldsNothing(string? raw)
    {
        var valid = FlutterwavePaymentOptions.TryNormalize(raw, out var normalized);

        Assert.True(valid);
        Assert.Null(normalized);
    }

    /// <summary>
    /// A list of lower case names is valid, and the spaces around each name are dropped.
    /// </summary>
    /// <param name="raw">The setting value.</param>
    /// <param name="expected">The value the request carries.</param>
    [Theory]
    [InlineData("card", "card")]
    [InlineData("card,mpesa,mobilemoneyghana", "card,mpesa,mobilemoneyghana")]
    [InlineData(" card , ussd ", "card,ussd")]
    public void TryNormalize_WithPlainNames_ReturnsThemJoinedByCommas(string raw, string expected)
    {
        var valid = FlutterwavePaymentOptions.TryNormalize(raw, out var normalized);

        Assert.True(valid);
        Assert.Equal(expected, normalized);
    }

    /// <summary>
    /// An empty entry, a name that is not lower case letters, a repeated name and another separator are refused.
    /// </summary>
    /// <param name="raw">The setting value.</param>
    [Theory]
    [InlineData("card,")]
    [InlineData(",card")]
    [InlineData("card,,ussd")]
    [InlineData("Card")]
    [InlineData("card2")]
    [InlineData("card mpesa")]
    [InlineData("card;mpesa")]
    [InlineData("card,card")]
    public void TryNormalize_WithAnythingElse_IsRefused(string raw)
    {
        var valid = FlutterwavePaymentOptions.TryNormalize(raw, out var normalized);

        Assert.False(valid);
        Assert.Null(normalized);
    }

    /// <summary>
    /// A name over the limit and a list over the limit are refused, and the limits themselves are accepted.
    /// </summary>
    [Fact]
    public void TryNormalize_AtAndOverTheLimits_AcceptsTheLimitAndRefusesBeyond()
    {
        var longest = new string('a', FlutterwavePaymentOptions.MaxNameLength);
        var tooLong = new string('a', FlutterwavePaymentOptions.MaxNameLength + 1);
        var full = string.Join(',', Enumerable.Range(0, FlutterwavePaymentOptions.MaxOptions).Select(Name));
        var over = full + ",zzz";

        Assert.True(FlutterwavePaymentOptions.TryNormalize(longest, out _));
        Assert.False(FlutterwavePaymentOptions.TryNormalize(tooLong, out _));
        Assert.True(FlutterwavePaymentOptions.TryNormalize(full, out _));
        Assert.False(FlutterwavePaymentOptions.TryNormalize(over, out _));
    }

    /// <summary>
    /// Builds a distinct name of lower case letters from a number.
    /// </summary>
    /// <param name="number">The number, from 0 to 25.</param>
    /// <returns>A name that no other number gives.</returns>
    private static string Name(int number)
    {
        return "m" + (char)('a' + number);
    }
}
