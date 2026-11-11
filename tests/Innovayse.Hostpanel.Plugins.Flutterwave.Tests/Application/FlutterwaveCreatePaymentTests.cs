using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Application;

/// <summary>
/// Starting a payment: the request Flutterwave gets, the address the payer is sent to, and what is refused before any
/// call.
/// </summary>
public sealed class FlutterwaveCreatePaymentTests
{
    /// <summary>
    /// The address the payer comes back to.
    /// </summary>
    private const string ReturnUrl = "https://panel.example.com/invoices/42/return";

    /// <summary>
    /// Builds the instruction of a payment of 10.50 dollars.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="returnUrl">The address the payer comes back to.</param>
    /// <param name="description">The description, or <see langword="null"/> for none.</param>
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(
        string orderNumber = FlutterwaveSamples.OrderNumber,
        long amountMinor = 1050,
        string returnUrl = ReturnUrl,
        string? description = "Invoice 42")
    {
        return new PaymentInstruction(orderNumber, amountMinor, returnUrl, description, "en");
    }

    /// <summary>
    /// Sets up the fake to answer the creation of a payment.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="body">The body to answer.</param>
    private static void ReplyToCreate(GatewayHarness harness, string? body = null)
    {
        harness.Handler.Reply(
            HttpMethod.Post, FlutterwaveSamples.PaymentsPath, HttpStatusCode.OK, body ?? FlutterwaveSamples.Created());
    }

    /// <summary>
    /// A payment is a POST with the bearer key whose body names the reference built from the order number, the exact
    /// decimal amount, the configured currency, the return address and the configured customer; the session carries the
    /// reference as its order id and the hosted link as its address.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithAValidInstruction_SendsThePaymentAndReturnsTheLink()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal(FlutterwaveSamples.Reference, session.GatewayOrderId);
        Assert.Equal(FlutterwaveSamples.Link, session.RedirectUrl);
        var sent = Assert.Single(harness.Handler.Requests);
        Assert.Equal(HttpMethod.Post, sent.Method);
        Assert.Equal("api.flutterwave.com", sent.Host);
        Assert.Equal("Bearer " + GatewayHarness.SecretKey, sent.Headers["Authorization"]);
        using var body = JsonDocument.Parse(sent.Body);
        var root = body.RootElement;
        Assert.Equal(FlutterwaveSamples.Reference, root.GetProperty("tx_ref").GetString());
        Assert.Equal(10.5m, root.GetProperty("amount").GetDecimal());
        Assert.Equal("USD", root.GetProperty("currency").GetString());
        Assert.Equal(ReturnUrl, root.GetProperty("redirect_url").GetString());
        Assert.Equal(GatewayHarness.CustomerEmail, root.GetProperty("customer").GetProperty("email").GetString());
        Assert.Equal("Invoice 42", root.GetProperty("customizations").GetProperty("description").GetString());
    }

    /// <summary>
    /// A zero-decimal currency is sent as a whole number, not scaled.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_InACurrencyWithoutDecimals_SendsTheAmountAsIs()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.Currency] = "UGX" });
        ReplyToCreate(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: 15000), CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.Equal(15000m, body.RootElement.GetProperty("amount").GetDecimal());
        Assert.Equal("UGX", body.RootElement.GetProperty("currency").GetString());
    }

    /// <summary>
    /// The amount is exact to the minor unit even where a binary fraction would not be.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithOneMinorUnit_SendsTheAmountExactly()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: 1), CancellationToken.None);

        var sent = harness.Handler.Requests.Single();
        Assert.Contains("\"amount\":0.01", sent.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A blank description leaves the customizations out, and a long one is cut to the length the plugin sends.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithABlankOrLongDescription_OmitsOrCutsIt()
    {
        var blank = new GatewayHarness();
        ReplyToCreate(blank);
        var lengthy = new GatewayHarness();
        ReplyToCreate(lengthy);

        await blank.Gateway.CreatePaymentAsync(Instruction(description: "  "), CancellationToken.None);
        await lengthy.Gateway.CreatePaymentAsync(
            Instruction(description: new string('d', 300)), CancellationToken.None);

        using var blankBody = JsonDocument.Parse(blank.Handler.Requests.Single().Body);
        Assert.False(blankBody.RootElement.TryGetProperty("customizations", out _));
        using var longBody = JsonDocument.Parse(lengthy.Handler.Requests.Single().Body);
        var description = longBody.RootElement.GetProperty("customizations").GetProperty("description").GetString();
        Assert.Equal(100, description?.Length);
    }

    /// <summary>
    /// A return address that is not an absolute https address is refused before anything is sent.
    /// </summary>
    /// <param name="returnUrl">The return address.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("http://panel.example.com/return")]
    [InlineData("/invoices/42/return")]
    [InlineData("")]
    [InlineData("javascript:alert(1)")]
    public async Task CreatePaymentAsync_WithAReturnAddressThatIsNotHttps_RefusesBeforeAnyCall(string returnUrl)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(returnUrl: returnUrl), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An order number the reference cannot be built from, and an amount that is not above zero, are refused before
    /// anything is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithAnUnusableOrderNumberOrAmount_RefusesBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(orderNumber: "INV 1001"), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: 0), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The customer e-mail is required, and must be a plain address, before anything is sent.
    /// </summary>
    /// <param name="email">The setting value.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-address")]
    [InlineData("Billing <billing@example.com>")]
    public async Task CreatePaymentAsync_WithoutAValidCustomerEmail_RefusesBeforeAnyCall(string? email)
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [FlutterwaveConfigKeys.CustomerEmail] = email });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));

        Assert.Contains(FlutterwaveConfigKeys.CustomerEmail, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A checkout address that is not an https page of Flutterwave's domain, or no address at all, is never handed to
    /// the host.
    /// </summary>
    /// <param name="link">The address in the answer, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("http://checkout.flutterwave.com/v3/hosted/pay/abc")]
    [InlineData("https://checkout.flutterwave.com.evil.example/v3/hosted/pay/abc")]
    [InlineData("https://evil.example/pay")]
    [InlineData("https://user:secret@checkout.flutterwave.com/v3/hosted/pay/abc")]
    public async Task CreatePaymentAsync_WhenTheLinkIsNotAFlutterwavePage_Throws(string? link)
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, FlutterwaveSamples.Created(link));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));

        Assert.DoesNotContain("evil.example", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A refusal by Flutterwave, such as a reference it already holds, is raised with its status and nothing of the
    /// body or the key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WhenFlutterwaveRefuses_RaisesWithoutLeakingTheBody()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            FlutterwaveSamples.PaymentsPath,
            HttpStatusCode.BadRequest,
            FlutterwaveSamples.Error("Transaction reference has already been used"));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.Refused, ex.Kind);
        Assert.Equal(400, ex.HttpStatus);
        Assert.DoesNotContain("already been used", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SecretKey, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(harness.Logger.Entries, e => e.Message.Contains(GatewayHarness.SecretKey));
        Assert.DoesNotContain(harness.Logger.Entries, e => e.Message.Contains("already been used"));
    }

    /// <summary>
    /// The reference the payment was created under is the one the status is asked about.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ThenGetStatusAsync_AsksAboutTheSameReference()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness);
        harness.Handler.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyPath, HttpStatusCode.OK, FlutterwaveSamples.Transaction());

        var session = await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        await harness.Gateway.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        Assert.Equal("?tx_ref=" + session.GatewayOrderId, harness.Handler.Requests[1].Query);
    }
}
