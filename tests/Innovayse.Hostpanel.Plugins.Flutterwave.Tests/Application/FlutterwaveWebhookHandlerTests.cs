using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Application;

/// <summary>
/// The webhook route of the gateway: who is believed, what is asked of the host, and what is never done.
/// </summary>
public sealed class FlutterwaveWebhookHandlerTests
{
    /// <summary>
    /// The secret hash every test configures.
    /// </summary>
    private const string SecretHash = "Webhook-Secret-Hash-1";

    /// <summary>
    /// The header that carries the secret hash.
    /// </summary>
    private const string HashHeader = "verif-hash";

    /// <summary>
    /// A body of a finished charge for the sample reference, which claims it was successful.
    /// </summary>
    private static readonly string ChargeCompleted = Body("charge.completed", FlutterwaveSamples.Reference);

    /// <summary>
    /// Builds a webhook body that claims the transaction was successful and carries an amount.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <param name="reference">The <c>tx_ref</c>.</param>
    /// <returns>The body text.</returns>
    private static string Body(string eventName, string reference)
    {
        return "{\"event\":\"" + eventName + "\",\"data\":{\"id\":3091255,\"tx_ref\":\"" + reference
            + "\",\"status\":\"successful\",\"amount\":10.5,\"currency\":\"USD\"}}";
    }

    /// <summary>
    /// Builds the harness of a gateway whose webhook secret hash is set.
    /// </summary>
    /// <param name="hash">The secret hash, or <see langword="null"/> for none.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWithHash(string? hash = SecretHash)
    {
        return new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.WebhookSecretHash] = hash });
    }

    /// <summary>
    /// Builds the callback call of a webhook.
    /// </summary>
    /// <param name="host">The host API of the call.</param>
    /// <param name="body">The body text.</param>
    /// <param name="headerName">The name of the signature header.</param>
    /// <param name="headerValue">The value of the signature header, or <see langword="null"/> for no header.</param>
    /// <returns>The call.</returns>
    private static PluginCall Call(
        IPluginHostApi host, string body, string headerName = HashHeader, string? headerValue = SecretHash)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (headerValue is not null)
        {
            headers[headerName] = [headerValue];
        }

        return new PluginCall
        {
            Area = PluginArea.Callback,
            Method = PluginRouteMethod.Post,
            Route = "/webhook",
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new InMemoryPluginStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
        };
    }

    /// <summary>
    /// Reads the text of a raw reply.
    /// </summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>
    /// A finished charge with the right secret hash asks the host to read exactly that order once, and is answered with
    /// a plain 200.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_WithTheRightHashAndAChargeCompleted_AsksTheHostToReadTheOrder()
    {
        var harness = HarnessWithHash();
        var host = new FakeHostPaymentApi();

        var reply = await harness.Gateway.HandleAsync(Call(host, ChargeCompleted), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.Equal("ok", TextOf(reply));
        Assert.Equal("text/plain; charset=utf-8", reply.ContentType);
        Assert.Equal(new[] { FlutterwaveSamples.Reference }, host.ReadRequests.ToArray());
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The name of the header is found whatever its case.
    /// </summary>
    /// <param name="name">The header name as the host forwards it.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("verif-hash")]
    [InlineData("Verif-Hash")]
    [InlineData("VERIF-HASH")]
    public async Task HandleAsync_WithAnyCaseOfTheHeaderName_FindsTheHash(string name)
    {
        var harness = HarnessWithHash();
        var host = new FakeHostPaymentApi();

        var reply = await harness.Gateway.HandleAsync(Call(host, ChargeCompleted, name), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Single(host.ReadRequests);
    }

    /// <summary>
    /// A wrong hash, no header and no configured hash are all refused with 403, and the host is never asked anything.
    /// The refusal says nothing about the reason and the log never carries the hash.
    /// </summary>
    /// <param name="configured">The configured secret hash.</param>
    /// <param name="sent">The value of the header, or <see langword="null"/> for no header.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(SecretHash, "wrong")]
    [InlineData(SecretHash, null)]
    [InlineData(SecretHash, "")]
    [InlineData(null, SecretHash)]
    [InlineData("", SecretHash)]
    [InlineData(null, null)]
    public async Task HandleAsync_WithoutAProvenSender_RefusesWithForbidden(string? configured, string? sent)
    {
        var harness = HarnessWithHash(configured);
        var host = new FakeHostPaymentApi();

        var reply = await harness.Gateway.HandleAsync(
            Call(host, ChargeCompleted, headerValue: sent), CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Equal("forbidden", TextOf(reply));
        Assert.Empty(host.ReadRequests);
        Assert.DoesNotContain(harness.Logger.Entries, e => e.Message.Contains(SecretHash));
    }

    /// <summary>
    /// A header repeated with two values is ambiguous and is refused, even when one of them is the right hash.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_WithARepeatedHeader_RefusesWithForbidden()
    {
        var harness = HarnessWithHash();
        var host = new FakeHostPaymentApi();
        var call = new PluginCall
        {
            Area = PluginArea.Callback,
            Method = PluginRouteMethod.Post,
            Route = "/webhook",
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new InMemoryPluginStore(),
            Headers = new Dictionary<string, IReadOnlyList<string>> { [HashHeader] = ["wrong", SecretHash] },
            Body = Encoding.UTF8.GetBytes(ChargeCompleted),
        };

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.ReadRequests);
    }

    /// <summary>
    /// A host that cannot take the request is still answered 200, so Flutterwave does not retry, and the payment is
    /// then settled by the host's polling.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_WhenTheHostOffersNoReadRequest_AnswersOkAndCallsNothing()
    {
        var harness = HarnessWithHash();

        var reply = await harness.Gateway.HandleAsync(
            Call(new FakeHostApi(), ChargeCompleted), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal("ok", TextOf(reply));
    }

    /// <summary>
    /// Another event, and a reference this plugin never issued, are acknowledged and ignored: the host is asked nothing.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <param name="reference">The reference.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("transfer.completed", FlutterwaveSamples.Reference)]
    [InlineData("charge.completed", "other-system-20261112031500")]
    [InlineData("charge.completed", "hp-INV 1-20261112031500")]
    [InlineData("charge.completed", "hp-INV-1001")]
    [InlineData("charge.completed", "hp--20261112031500")]
    public async Task HandleAsync_WithAnotherEventOrAForeignReference_AnswersOkAndAsksNothing(
        string eventName, string reference)
    {
        var harness = HarnessWithHash();
        var host = new FakeHostPaymentApi();

        var reply = await harness.Gateway.HandleAsync(Call(host, Body(eventName, reference)), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.ReadRequests);
    }

    /// <summary>
    /// A body that cannot be read is answered 400 and the host is asked nothing.
    /// </summary>
    /// <param name="body">The body text.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"event\":\"charge.completed\"}")]
    public async Task HandleAsync_WithAMalformedBody_AnswersBadRequest(string body)
    {
        var harness = HarnessWithHash();
        var host = new FakeHostPaymentApi();

        var reply = await harness.Gateway.HandleAsync(Call(host, body), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal("unreadable", TextOf(reply));
        Assert.Empty(host.ReadRequests);
    }

    /// <summary>
    /// Nothing in the body decides a payment: a body that claims a successful transaction only has the order read, and
    /// the plugin makes no call to Flutterwave itself.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_WhenTheBodyClaimsSuccess_OnlyRequestsAReadAndSettlesNothing()
    {
        var harness = HarnessWithHash();
        var host = new FakeHostPaymentApi();

        await harness.Gateway.HandleAsync(Call(host, ChargeCompleted), CancellationToken.None);

        Assert.Equal(new[] { FlutterwaveSamples.Reference }, host.ReadRequests.ToArray());
        Assert.Empty(harness.Handler.Requests);
    }
}
