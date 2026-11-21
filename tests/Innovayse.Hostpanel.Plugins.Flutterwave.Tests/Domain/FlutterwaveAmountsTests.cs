using System.Globalization;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The conversion between minor units and Flutterwave's decimal amounts: exact in both directions, never rounded, never
/// overflowing.
/// </summary>
public sealed class FlutterwaveAmountsTests
{
    /// <summary>
    /// Finds a currency the plugin charges in.
    /// </summary>
    /// <param name="alpha">The alphabetic code.</param>
    /// <returns>The currency.</returns>
    private static FlutterwaveCurrency Currency(string alpha)
    {
        return FlutterwaveCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException($"{alpha} is not a currency of the plugin.");
    }

    /// <summary>
    /// Reads a decimal written with a point.
    /// </summary>
    /// <param name="text">The amount text.</param>
    /// <returns>The amount.</returns>
    private static decimal Amount(string text)
    {
        return decimal.Parse(text, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A minor-unit amount is written in the currency itself, with the decimals of the currency, exactly.
    /// </summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="alpha">The currency.</param>
    /// <param name="expected">The expected decimal amount.</param>
    [Theory]
    [InlineData(1050L, "USD", "10.50")]
    [InlineData(5L, "USD", "0.05")]
    [InlineData(100L, "USD", "1")]
    [InlineData(123456789L, "NGN", "1234567.89")]
    [InlineData(1500L, "UGX", "1500")]
    [InlineData(1L, "XOF", "1")]
    [InlineData(long.MaxValue, "USD", "92233720368547758.07")]
    public void ToDecimal_WithMinorUnits_WritesTheAmountInTheCurrencyItself(
        long amountMinor,
        string alpha,
        string expected)
    {
        Assert.Equal(Amount(expected), FlutterwaveAmounts.ToDecimal(amountMinor, Currency(alpha)));
    }

    /// <summary>
    /// An amount that is zero or negative is refused before anything is sent.
    /// </summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void ToDecimal_WithZeroOrNegative_Throws(long amountMinor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FlutterwaveAmounts.ToDecimal(amountMinor, Currency("USD")));
    }

    /// <summary>
    /// A decimal amount that is a whole number of minor units is read back exactly, whatever its trailing zeros.
    /// </summary>
    /// <param name="amount">The decimal amount.</param>
    /// <param name="alpha">The currency.</param>
    /// <param name="expected">The expected minor units.</param>
    [Theory]
    [InlineData("10.5", "USD", 1050L)]
    [InlineData("10.50", "USD", 1050L)]
    [InlineData("0.01", "USD", 1L)]
    [InlineData("1500", "UGX", 1500L)]
    [InlineData("1500.0", "UGX", 1500L)]
    [InlineData("92233720368547758.07", "USD", long.MaxValue)]
    public void ToMinor_WithAWholeNumberOfMinorUnits_ReadsIt(string amount, string alpha, long expected)
    {
        Assert.Equal(expected, FlutterwaveAmounts.ToMinor(Amount(amount), Currency(alpha)));
    }

    /// <summary>
    /// An amount that is not a whole number of minor units, is not above zero or does not fit a long is refused, never
    /// rounded and never wrapped around.
    /// </summary>
    /// <param name="amount">The decimal amount.</param>
    /// <param name="alpha">The currency.</param>
    [Theory]
    [InlineData("10.505", "USD")]
    [InlineData("0.001", "USD")]
    [InlineData("0.5", "UGX")]
    [InlineData("0", "USD")]
    [InlineData("-10.50", "USD")]
    [InlineData("92233720368547758.08", "USD")]
    [InlineData("79228162514264337593543950335", "USD")]
    [InlineData("9223372036854775808", "UGX")]
    public void ToMinor_WithAnInexactAmount_ReturnsNull(string amount, string alpha)
    {
        Assert.Null(FlutterwaveAmounts.ToMinor(Amount(amount), Currency(alpha)));
    }

    /// <summary>
    /// A missing amount is refused.
    /// </summary>
    [Fact]
    public void ToMinor_WithNoAmount_ReturnsNull()
    {
        Assert.Null(FlutterwaveAmounts.ToMinor(null, Currency("USD")));
    }

    /// <summary>
    /// Writing an amount and reading it back gives the same minor units, for every decimals the currencies have.
    /// </summary>
    /// <param name="alpha">The currency.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    [Theory]
    [InlineData("USD", 1L)]
    [InlineData("USD", 99999999L)]
    [InlineData("UGX", 1L)]
    [InlineData("UGX", 99999999L)]
    public void ToDecimal_ThenToMinor_ReturnsTheSameAmount(string alpha, long amountMinor)
    {
        var currency = Currency(alpha);

        var written = FlutterwaveAmounts.ToDecimal(amountMinor, currency);

        Assert.Equal(amountMinor, FlutterwaveAmounts.ToMinor(written, currency));
    }

    /// <summary>
    /// Every currency the plugin offers has its minor unit in the SDK's table, so no offered currency can fail to
    /// convert at the first payment.
    /// </summary>
    [Fact]
    public void ToDecimal_WithEveryOfferedCurrency_ConvertsOneMinorUnitBackExactly()
    {
        Assert.NotEmpty(FlutterwaveCurrencies.All);
        foreach (var currency in FlutterwaveCurrencies.All)
        {
            Assert.Equal(1L, FlutterwaveAmounts.ToMinor(FlutterwaveAmounts.ToDecimal(1L, currency), currency));
        }
    }
}
