using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Application;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Application;

/// <summary>
/// How the settings of the plugin choose the mode, the currency and what is required, and that a bad setting stops the
/// plugin before anything is sent.
/// </summary>
public sealed class FlutterwaveConfigurationTests
{
    /// <summary>
    /// A live key used by the tests that switch the mode to live.
    /// </summary>
    private const string LiveKey = "FLWSECK-live-VALUE-X";

    /// <summary>
    /// Sets up the fake to answer the verification of the sample transaction.
    /// </summary>
    /// <param name="harness">The harness.</param>
    private static void ReplyWithATransaction(GatewayHarness harness)
    {
        harness.Handler.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyPath, HttpStatusCode.OK, FlutterwaveSamples.Transaction());
    }

    /// <summary>
    /// The mode decides which key is accepted and sent: an empty or blank mode is the test mode, and the key goes out
    /// as the bearer token of the one Flutterwave host.
    /// </summary>
    /// <param name="mode">The mode setting.</param>
    /// <param name="key">The key that suits the mode.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("test", GatewayHarness.SecretKey)]
    [InlineData(null, GatewayHarness.SecretKey)]
    [InlineData("", GatewayHarness.SecretKey)]
    [InlineData("   ", GatewayHarness.SecretKey)]
    [InlineData("live", LiveKey)]
    public async Task Mode_WhenSetToAKnownValue_ChoosesTheKeyThatIsAccepted(string? mode, string key)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [FlutterwaveConfigKeys.Mode] = mode,
            [FlutterwaveConfigKeys.SecretKey] = key,
        });
        ReplyWithATransaction(harness);

        await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        var sent = Assert.Single(harness.Handler.Requests);
        Assert.Equal("api.flutterwave.com", sent.Host);
        Assert.Equal("Bearer " + key, sent.Headers["Authorization"]);
    }

    /// <summary>
    /// A mode that is not exactly test or live, in another case or with spaces around it, is refused instead of
    /// guessed, so live money is never reached by a typo.
    /// </summary>
    /// <param name="mode">The mode setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("production")]
    [InlineData("TEST")]
    [InlineData("Live")]
    [InlineData(" live ")]
    public async Task Mode_WhenSetToAnyOtherValue_RefusesBeforeAnyCall(string mode)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.Mode] = mode });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A key that does not positively belong to the environment of the mode, whether of the other environment or of no
    /// known one, is refused before anything is sent, and the message never carries the key.
    /// </summary>
    /// <param name="mode">The mode setting.</param>
    /// <param name="key">The key that does not suit the mode.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("live", "FLWSECK_TEST-secret-VALUE-X")]
    [InlineData("test", "FLWSECK-secret-VALUE-X")]
    [InlineData(null, "FLWSECK-secret-VALUE-X")]
    [InlineData("test", "unknown-prefix-secret-VALUE")]
    [InlineData("live", "unknown-prefix-secret-VALUE")]
    public async Task SecretKey_WhenItDoesNotSuitTheMode_IsRefusedBeforeAnyCall(string? mode, string key)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [FlutterwaveConfigKeys.Mode] = mode,
            [FlutterwaveConfigKeys.SecretKey] = key,
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None));

        Assert.DoesNotContain("secret-VALUE", ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The secret key is required before anything is sent.
    /// </summary>
    /// <param name="key">The missing or blank key.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SecretKey_WhenMissingOrBlank_IsRefusedBeforeAnyCall(string? key)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.SecretKey] = key });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None));

        Assert.Contains(FlutterwaveConfigKeys.SecretKey, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A key pasted with spaces around it is trimmed before it is checked and sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SecretKey_WhenPastedWithSpaces_IsTrimmedBeforeItIsSent()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [FlutterwaveConfigKeys.SecretKey] = "  " + GatewayHarness.SecretKey + " ",
        });
        ReplyWithATransaction(harness);

        await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal("Bearer " + GatewayHarness.SecretKey, harness.Handler.Requests.Single().Headers["Authorization"]);
    }

    /// <summary>
    /// The currency setting decides the numeric code the host compares invoices against; an empty one means US dollars.
    /// </summary>
    /// <param name="alpha">The currency setting.</param>
    /// <param name="numeric">The expected numeric code.</param>
    [Theory]
    [InlineData("USD", "840")]
    [InlineData("NGN", "566")]
    [InlineData("UGX", "800")]
    [InlineData(null, "840")]
    [InlineData("  ", "840")]
    public void CurrencyCode_WhenTheSettingChanges_FollowsIt(string? alpha, string numeric)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.Currency] = alpha });

        Assert.Equal(numeric, harness.Gateway.CurrencyCode);
    }

    /// <summary>
    /// The plugin charges only in its own currency; an invoice in another one is not offered Flutterwave.
    /// </summary>
    [Fact]
    public void AcceptsCurrency_WhenAskedAboutAnotherCurrency_IsFalse()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.Currency] = "EUR" });
        IPaymentPlugin plugin = harness.Gateway;

        Assert.True(plugin.AcceptsCurrency("978"));
        Assert.False(plugin.AcceptsCurrency("840"));
    }

    /// <summary>
    /// A currency the plugin does not charge in, or one that is not written exactly as the setting offers it, is
    /// refused when the plugin is used.
    /// </summary>
    /// <param name="currency">The currency setting.</param>
    [Theory]
    [InlineData("AMD")]
    [InlineData("ngn")]
    [InlineData(" USD")]
    public void CurrencyCode_WhenTheCurrencyIsUnsupported_Throws(string currency)
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [FlutterwaveConfigKeys.Currency] = currency });

        Assert.Throws<InvalidOperationException>(() => harness.Gateway.CurrencyCode);
    }

    /// <summary>
    /// The plugin id matches the manifest id, which is also the middle segment of every setting key.
    /// </summary>
    [Fact]
    public void PluginId_WhenReadFromTheGateway_IsFlutterwave()
    {
        Assert.Equal("flutterwave", FlutterwavePaymentGateway.PluginId);
    }
}
