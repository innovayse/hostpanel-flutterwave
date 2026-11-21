using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The currencies the plugin charges in.
/// </summary>
public sealed class FlutterwaveCurrenciesTests
{
    /// <summary>
    /// A currency is found by its code exactly as the setting offers it, with its numeric code.
    /// </summary>
    /// <param name="code">The code as written.</param>
    /// <param name="numeric">The expected numeric code.</param>
    [Theory]
    [InlineData("USD", "840")]
    [InlineData("NGN", "566")]
    [InlineData("UGX", "800")]
    [InlineData("XOF", "952")]
    public void FromAlpha_WithAnExactCode_FindsTheCurrency(string code, string numeric)
    {
        var currency = FlutterwaveCurrencies.FromAlpha(code);

        Assert.Equal(new FlutterwaveCurrency(code, numeric), currency);
    }

    /// <summary>
    /// Every offered currency has a minor unit in the SDK table, so a currency added to the manifest without one fails
    /// here instead of at the first payment.
    /// </summary>
    [Fact]
    public void All_WhenInspected_AreKnownToThePluginMoneyTable()
    {
        var unknown = FlutterwaveCurrencies.All
            .Where(currency => !PluginMoney.TryGetMinorUnitDigits(currency.Numeric, out _))
            .Select(currency => currency.Alpha)
            .ToList();

        Assert.Empty(unknown);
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
