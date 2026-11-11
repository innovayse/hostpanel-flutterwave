using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The currencies the plugin charges in.
/// </summary>
public sealed class FlutterwaveCurrenciesTests
{
    /// <summary>
    /// A currency is found by its code in any case, with its numeric code and its decimals.
    /// </summary>
    /// <param name="code">The code as written.</param>
    /// <param name="alpha">The expected alphabetic code.</param>
    /// <param name="numeric">The expected numeric code.</param>
    /// <param name="exponent">The expected number of decimals.</param>
    [Theory]
    [InlineData("USD", "USD", "840", 2)]
    [InlineData("ngn", "NGN", "566", 2)]
    [InlineData("Ugx", "UGX", "800", 0)]
    [InlineData("XOF", "XOF", "952", 0)]
    public void FromAlpha_WithACodeInAnyCase_FindsTheCurrency(string code, string alpha, string numeric, int exponent)
    {
        var currency = FlutterwaveCurrencies.FromAlpha(code);

        Assert.Equal(new FlutterwaveCurrency(alpha, numeric, exponent), currency);
    }

    /// <summary>
    /// A currency the plugin does not charge in, and a missing code, are not found.
    /// </summary>
    /// <param name="code">The code as written.</param>
    [Theory]
    [InlineData("JPY")]
    [InlineData("")]
    [InlineData(null)]
    public void FromAlpha_WithAnotherCurrency_FindsNothing(string? code)
    {
        Assert.Null(FlutterwaveCurrencies.FromAlpha(code));
    }
}
