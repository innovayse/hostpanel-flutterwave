using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The <c>tx_ref</c> built from an order number.
/// </summary>
public sealed class FlutterwaveReferencesTests
{
    /// <summary>
    /// The reference is the order number behind the plugin prefix, and the same order number always gives the same one.
    /// </summary>
    [Fact]
    public void ForPayment_WithAnOrderNumber_PrefixesIt()
    {
        Assert.Equal("hp-INV-1001_a", FlutterwaveReferences.ForPayment("INV-1001_a"));
        Assert.Equal(FlutterwaveReferences.ForPayment("INV-1001"), FlutterwaveReferences.ForPayment("INV-1001"));
    }

    /// <summary>
    /// The longest accepted order number is accepted.
    /// </summary>
    [Fact]
    public void ForPayment_WithTheLongestOrderNumber_Accepts()
    {
        var orderNumber = new string('a', FlutterwaveReferences.MaxOrderNumberLength);

        Assert.Equal(FlutterwaveReferences.Prefix + orderNumber, FlutterwaveReferences.ForPayment(orderNumber));
    }

    /// <summary>
    /// An order number that is empty, too long or holds a character outside letters, digits, hyphens and underscores is
    /// refused.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    [Theory]
    [InlineData("")]
    [InlineData("INV 1001")]
    [InlineData("INV/1001")]
    [InlineData("INV&tx_ref=other")]
    [InlineData("INV-é")]
    [InlineData("INV-١")]
    public void ForPayment_WithAnUnusableOrderNumber_Throws(string orderNumber)
    {
        Assert.Throws<ArgumentException>(() => FlutterwaveReferences.ForPayment(orderNumber));
    }

    /// <summary>
    /// An order number one character over the limit is refused.
    /// </summary>
    [Fact]
    public void ForPayment_WithAnOrderNumberOverTheLimit_Throws()
    {
        var orderNumber = new string('a', FlutterwaveReferences.MaxOrderNumberLength + 1);

        Assert.Throws<ArgumentException>(() => FlutterwaveReferences.ForPayment(orderNumber));
    }
}
