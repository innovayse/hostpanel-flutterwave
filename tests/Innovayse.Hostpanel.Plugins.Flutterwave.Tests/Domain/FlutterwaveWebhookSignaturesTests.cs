using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The check that a webhook carries the secret hash the merchant configured.
/// </summary>
public sealed class FlutterwaveWebhookSignaturesTests
{
    /// <summary>
    /// The same text on both sides matches, and nothing else does: another value, a different case and a value with an
    /// extra character are all refused.
    /// </summary>
    /// <param name="header">The value of the header.</param>
    /// <param name="expected">Whether it must match the configured hash <c>Secret-Hash-1</c>.</param>
    [Theory]
    [InlineData("Secret-Hash-1", true)]
    [InlineData("secret-hash-1", false)]
    [InlineData("Secret-Hash-1 ", false)]
    [InlineData("Secret-Hash-", false)]
    [InlineData("other", false)]
    public void Matches_WithAConfiguredHash_AcceptsOnlyTheSameText(string header, bool expected)
    {
        Assert.Equal(expected, FlutterwaveWebhookSignatures.Matches("Secret-Hash-1", header));
    }

    /// <summary>
    /// A missing or empty hash on either side never matches, even when both are missing, so an unconfigured plugin
    /// accepts nothing.
    /// </summary>
    /// <param name="configured">The configured hash.</param>
    /// <param name="header">The value of the header.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(null, "Secret-Hash-1")]
    [InlineData("", "Secret-Hash-1")]
    [InlineData("Secret-Hash-1", null)]
    [InlineData("Secret-Hash-1", "")]
    public void Matches_WithAMissingSide_IsRefused(string? configured, string? header)
    {
        Assert.False(FlutterwaveWebhookSignatures.Matches(configured, header));
    }
}
