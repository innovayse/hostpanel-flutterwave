using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The currencies the plugin charges in.
/// </summary>
public sealed class FlutterwaveCurrenciesTests
{
    /// <summary>
    /// A currency is found by its code exactly as the setting offers it, with its numeric code and its decimals.
    /// </summary>
    /// <param name="code">The code as written.</param>
    /// <param name="numeric">The expected numeric code.</param>
    /// <param name="exponent">The expected number of decimals.</param>
    [Theory]
    [InlineData("USD", "840", 2)]
    [InlineData("NGN", "566", 2)]
    [InlineData("UGX", "800", 0)]
    [InlineData("XOF", "952", 0)]
    public void FromAlpha_WithAnExactCode_FindsTheCurrency(string code, string numeric, int exponent)
    {
        var currency = FlutterwaveCurrencies.FromAlpha(code);

        Assert.Equal(new FlutterwaveCurrency(code, numeric, exponent), currency);
    }

    /// <summary>
    /// A currency the plugin does not charge in, a code in another case, a code with spaces and a missing code are not
    /// found.
    /// </summary>
    /// <param name="code">The code as written.</param>
    [Theory]
    [InlineData("JPY")]
    [InlineData("ngn")]
    [InlineData("Ugx")]
    [InlineData(" USD")]
    [InlineData("")]
    [InlineData(null)]
    public void FromAlpha_WithAnythingElse_FindsNothing(string? code)
    {
        Assert.Null(FlutterwaveCurrencies.FromAlpha(code));
    }
}
