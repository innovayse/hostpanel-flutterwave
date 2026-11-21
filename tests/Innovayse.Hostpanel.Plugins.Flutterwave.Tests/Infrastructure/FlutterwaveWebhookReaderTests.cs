using System.Text;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Infrastructure;

/// <summary>
/// Reading the body of a Flutterwave webhook.
/// </summary>
public sealed class FlutterwaveWebhookReaderTests
{
    /// <summary>
    /// Reads a text as the body of a webhook.
    /// </summary>
    /// <param name="json">The body text.</param>
    /// <returns>The event, or <see langword="null"/> when the body is not a usable webhook.</returns>
    private static FlutterwaveWebhookEvent? Read(string json)
    {
        return new FlutterwaveWebhookReader().Read(Encoding.UTF8.GetBytes(json));
    }

    /// <summary>
    /// The event name and the reference are read from a body of the documented shape, and the other members, among them
    /// the status and the amount, are ignored.
    /// </summary>
    [Fact]
    public void Read_WithAChargeCompletedBody_ReturnsTheEventAndTheReference()
    {
        var json = "{\"event\":\"charge.completed\",\"data\":{\"id\":3091255,\"tx_ref\":\""
            + FlutterwaveSamples.Reference + "\",\"status\":\"successful\",\"amount\":10.5}}";

        var webhook = Read(json);

        Assert.Equal(new FlutterwaveWebhookEvent("charge.completed", FlutterwaveSamples.Reference), webhook);
    }

    /// <summary>
    /// A body that is not JSON, not an object of the expected shape, has a member of the wrong type or names no event or
    /// no reference is no webhook.
    /// </summary>
    /// <param name="json">The body text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"event\":\"charge.completed\"}")]
    [InlineData("{\"event\":\"charge.completed\",\"data\":{}}")]
    [InlineData("{\"event\":\"charge.completed\",\"data\":{\"tx_ref\":\"  \"}}")]
    [InlineData("{\"event\":\"\",\"data\":{\"tx_ref\":\"hp-A-20261112031500\"}}")]
    [InlineData("{\"event\":5,\"data\":{\"tx_ref\":\"hp-A-20261112031500\"}}")]
    [InlineData("{\"event\":\"charge.completed\",\"data\":{\"tx_ref\":12}}")]
    [InlineData("{\"event\":\"charge.completed\",\"data\":\"x\"}")]
    public void Read_WithAnUnusableBody_ReturnsNothing(string json)
    {
        Assert.Null(Read(json));
    }

    /// <summary>
    /// A body over the limit is refused without being parsed, and one of exactly the limit is still read.
    /// </summary>
    [Fact]
    public void Read_WithABodyOverTheLimit_ReturnsNothing()
    {
        const string head = "{\"event\":\"charge.completed\",\"data\":{\"tx_ref\":\"hp-A-20261112031500\"},\"pad\":\"";
        const string tail = "\"}";
        var exact = head + new string('x', FlutterwaveWebhookReader.MaxBodyBytes - head.Length - tail.Length) + tail;

        Assert.NotNull(Read(exact));
        Assert.Null(Read(exact + " "));
    }
}
