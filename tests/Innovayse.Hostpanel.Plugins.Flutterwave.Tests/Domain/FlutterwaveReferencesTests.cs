using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The <c>tx_ref</c> built from an order number and the start of a session, and the start read back from it.
/// </summary>
public sealed class FlutterwaveReferencesTests
{
    /// <summary>
    /// The longest reference the plugin sends, in characters: the prefix, an order number of the longest accepted
    /// length, the separator and the fourteen digit start. The README states this figure.
    /// </summary>
    private const int MaxReferenceLength = 78;

    /// <summary>
    /// The reference is the order number behind the plugin prefix, followed by the UTC start of the session to the
    /// second.
    /// </summary>
    [Fact]
    public void ForPayment_WithAnOrderNumber_PrefixesItAndAppendsTheStart()
    {
        var reference = FlutterwaveReferences.ForPayment("INV-1001_a", FlutterwaveSamples.StartedAt);

        Assert.Equal("hp-INV-1001_a-20261112031500", reference);
    }

    /// <summary>
    /// A start in another offset is written in UTC, and the fraction of a second is dropped.
    /// </summary>
    [Fact]
    public void ForPayment_WithAStartInAnotherOffset_WritesUtcToTheSecond()
    {
        var startedAt = new DateTimeOffset(2026, 11, 12, 7, 15, 0, 999, TimeSpan.FromHours(4));

        Assert.Equal("hp-INV-1001-20261112031500", FlutterwaveReferences.ForPayment("INV-1001", startedAt));
    }

    /// <summary>
    /// The longest accepted order number is accepted, and the reference built from it is the longest one the plugin
    /// sends.
    /// </summary>
    [Fact]
    public void ForPayment_WithTheLongestOrderNumber_AcceptsAndBuildsTheLongestReference()
    {
        var orderNumber = new string('a', FlutterwaveReferences.MaxOrderNumberLength);

        var reference = FlutterwaveReferences.ForPayment(orderNumber, FlutterwaveSamples.StartedAt);

        Assert.Equal(FlutterwaveReferences.Prefix + orderNumber + "-20261112031500", reference);
        Assert.Equal(MaxReferenceLength, reference.Length);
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
        Assert.Throws<ArgumentException>(
            () => FlutterwaveReferences.ForPayment(orderNumber, FlutterwaveSamples.StartedAt));
    }

    /// <summary>
    /// An order number one character over the limit is refused.
    /// </summary>
    [Fact]
    public void ForPayment_WithAnOrderNumberOverTheLimit_Throws()
    {
        var orderNumber = new string('a', FlutterwaveReferences.MaxOrderNumberLength + 1);

        Assert.Throws<ArgumentException>(
            () => FlutterwaveReferences.ForPayment(orderNumber, FlutterwaveSamples.StartedAt));
    }

    /// <summary>
    /// The start written into a reference is read back, whatever hyphens and digits the order number holds.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    [Theory]
    [InlineData("INV-1001")]
    [InlineData("a")]
    [InlineData("INV-20260101000000")]
    [InlineData("12-34-56")]
    public void StartedAt_WithAReferenceTheGatewayIssued_ReadsTheStartBack(string orderNumber)
    {
        var reference = FlutterwaveReferences.ForPayment(orderNumber, FlutterwaveSamples.StartedAt);

        Assert.Equal(FlutterwaveSamples.StartedAt, FlutterwaveReferences.StartedAt(reference));
    }

    /// <summary>
    /// A reference without the plugin prefix, without a start, with a start that is not a real time, or with nothing in
    /// front of the start has no readable start.
    /// </summary>
    /// <param name="reference">The reference.</param>
    [Theory]
    [InlineData("")]
    [InlineData("hp-INV-1001")]
    [InlineData("hp-")]
    [InlineData("hp--20261112031500")]
    [InlineData("INV-1001-20261112031500")]
    [InlineData("hp-INV-1001-2026111203150")]
    [InlineData("hp-INV-1001-202611120315000")]
    [InlineData("hp-INV-1001-20261312031500")]
    [InlineData("hp-INV-1001-20261112256100")]
    [InlineData("hp-INV-1001-2026111203150a")]
    [InlineData("hp-INV-1001_20261112031500")]
    public void StartedAt_WithAReferenceThatCarriesNoStart_ReturnsNull(string reference)
    {
        Assert.Null(FlutterwaveReferences.StartedAt(reference));
    }

    /// <summary>
    /// A reference the plugin built, with the longest order number too, is recognised as issued by it.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    [Theory]
    [InlineData("INV-1001")]
    [InlineData("a")]
    [InlineData("INV_1001-a")]
    public void IsIssued_WithAReferenceTheMethodBuilt_ReturnsTrue(string orderNumber)
    {
        var longest = new string('x', FlutterwaveReferences.MaxOrderNumberLength);
        var reference = FlutterwaveReferences.ForPayment(orderNumber, FlutterwaveSamples.StartedAt);
        var longestReference = FlutterwaveReferences.ForPayment(longest, FlutterwaveSamples.StartedAt);

        Assert.True(FlutterwaveReferences.IsIssued(reference));
        Assert.True(FlutterwaveReferences.IsIssued(longestReference));
    }

    /// <summary>
    /// A reference of another shape is not issued by the plugin: no prefix, no readable start, an order number that is
    /// too long or holds a character the plugin never writes.
    /// </summary>
    /// <param name="reference">The reference.</param>
    [Theory]
    [InlineData("")]
    [InlineData("INV-1001-20261112031500")]
    [InlineData("hp-INV-1001")]
    [InlineData("hp--20261112031500")]
    [InlineData("hp-INV 1-20261112031500")]
    [InlineData("hp-INV.1-20261112031500")]
    public void IsIssued_WithAnyOtherReference_ReturnsFalse(string reference)
    {
        Assert.False(FlutterwaveReferences.IsIssued(reference));
    }

    /// <summary>
    /// An order number one character over the limit is not one the plugin issues.
    /// </summary>
    [Fact]
    public void IsIssued_WithAnOrderNumberOverTheLimit_ReturnsFalse()
    {
        var tooLong = "hp-" + new string('x', FlutterwaveReferences.MaxOrderNumberLength + 1) + "-20261112031500";

        Assert.False(FlutterwaveReferences.IsIssued(tooLong));
    }
}
