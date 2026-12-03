using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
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
        return new PaymentInstruction(
            orderNumber, amountMinor, returnUrl, description, "en", PayerEmail: GatewayHarness.CustomerEmail);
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
    /// A payment is a POST with the bearer key whose body names the reference built from the order number and the start
    /// of the session, the exact decimal amount, the configured currency, the return address, the configured customer
    /// and the lifetime of the checkout page; the session carries the reference as its order id and the hosted link as
    /// its address.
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
        Assert.Equal(
            FlutterwaveSessions.LifetimeMinutes,
            root.GetProperty("configurations").GetProperty("session_duration").GetInt32());
    }

    /// <summary>
    /// The payer's name and phone number the host passes are sent as the customer's name and phone number, and neither
    /// is ever written to the log, because both are personal data.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithAPayerNameAndPhone_SendsThemAndNeverLogsThem()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness);
        var instruction = new PaymentInstruction(
            FlutterwaveSamples.OrderNumber, 1050, ReturnUrl, "Invoice 42", "en", PayerEmail: GatewayHarness.CustomerEmail)
        {
            PayerName = "Ada Lovelace",
            PayerPhone = "+233201234567",
        };

        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        var customer = body.RootElement.GetProperty("customer");
        Assert.Equal("Ada Lovelace", customer.GetProperty("name").GetString());
        Assert.Equal("+233201234567", customer.GetProperty("phonenumber").GetString());
        Assert.DoesNotContain(harness.Logger.Entries, e => e.Message.Contains("Ada Lovelace"));
        Assert.DoesNotContain(harness.Logger.Entries, e => e.Message.Contains("+233201234567"));
    }

    /// <summary>
    /// The reference carries the time the session starts, so two attempts at different times never share one, and the
    /// start can be read back from it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_AtALaterTime_IssuesAReferenceThatCarriesThatStart()
    {
        var harness = new GatewayHarness();
        harness.Time.Advance(TimeSpan.FromMinutes(7));
        ReplyToCreate(harness);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal("hp-INV-1001-20261112032200", session.GatewayOrderId);
        Assert.Equal(
            FlutterwaveSamples.StartedAt.AddMinutes(7), FlutterwaveReferences.StartedAt(session.GatewayOrderId));
    }

    /// <summary>
    /// The payer is sent to the canonical form of the address that was checked, not to the text Flutterwave wrote.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WhenTheLinkIsNotCanonical_ReturnsTheCanonicalAddress()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, FlutterwaveSamples.Created("https://CHECKOUT.Flutterwave.com/pay/a b"));

        var session = await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal("https://checkout.flutterwave.com/pay/a%20b", session.RedirectUrl);
    }

    /// <summary>
    /// The whole life of a payment nobody pays: pending while the session is open, declined once it is over, which is
    /// what lets the host conclude the order.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ThenNobodyPays_IsPendingAndThenDeclined()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness);
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.NotFound,
            FlutterwaveSamples.Error("No transaction was found for this reference"));
        var session = await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        harness.Time.Advance(TimeSpan.FromMinutes(19));
        var open = await harness.Gateway.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);
        harness.Time.Advance(TimeSpan.FromMinutes(1));
        var over = await harness.Gateway.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, open.State);
        Assert.Equal(GatewayPaymentState.Declined, over.State);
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
    /// The address of the payer that the host passes is the customer Flutterwave gets, ahead of the setting, and it is
    /// never written to the log.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithAPayerEmail_SendsItInsteadOfTheSetting()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness);

        await harness.Gateway.CreatePaymentAsync(
            Instruction() with { PayerEmail = "payer@example.org" }, CancellationToken.None);

        var sent = Assert.Single(harness.Handler.Requests);
        using var body = JsonDocument.Parse(sent.Body);
        Assert.Equal("payer@example.org", body.RootElement.GetProperty("customer").GetProperty("email").GetString());
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain("payer@example.org", entry.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A payer the host passes no address for, or one that is not a plain address, is refused before anything is sent:
    /// there is no shared fallback address that would record every such payer as one customer.
    /// </summary>
    /// <param name="payerEmail">The address on the instruction, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-address")]
    [InlineData("Payer <payer@example.org>")]
    public async Task CreatePaymentAsync_WithoutAUsablePayerEmail_RefusesBeforeAnyCall(string? payerEmail)
    {
        var harness = new GatewayHarness();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(
                Instruction() with { PayerEmail = payerEmail }, CancellationToken.None));

        Assert.Contains("payer e-mail", ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The host's order number travels as <c>meta.order_number</c>, so the transaction can be found in the Flutterwave
    /// dashboard from the host's side.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithAnOrderNumber_SendsItAsMeta()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        Assert.Equal(
            FlutterwaveSamples.OrderNumber,
            body.RootElement.GetProperty("meta").GetProperty("order_number").GetString());
    }

    /// <summary>
    /// A payment in an additional currency the host names by its numeric code is sent in that currency, with the
    /// decimals of that currency; a currency that is neither the main nor an additional one is refused before any call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_InAnAdditionalCurrency_ChargesInThatCurrency()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [FlutterwaveConfigKeys.AdditionalCurrencies] = "KES, UGX" });
        ReplyToCreate(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: 15050) with { Currency = "404" }, CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction() with { Currency = "978" }, CancellationToken.None));

        var sent = Assert.Single(harness.Handler.Requests);
        using var body = JsonDocument.Parse(sent.Body);
        Assert.Equal("KES", body.RootElement.GetProperty("currency").GetString());
        Assert.Equal(150.5m, body.RootElement.GetProperty("amount").GetDecimal());
    }

    /// <summary>
    /// The host is told to offer Flutterwave for the main currency and the additional ones only, and a wrong list of
    /// additional currencies stops the plugin instead of offering or hiding a currency by accident.
    /// </summary>
    [Fact]
    public void AcceptsCurrency_FollowsTheMainAndAdditionalCurrencies()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [FlutterwaveConfigKeys.AdditionalCurrencies] = "EUR,KES" });
        var broken = new GatewayHarness(
            new Dictionary<string, string?> { [FlutterwaveConfigKeys.AdditionalCurrencies] = "EUR,EUR" });

        Assert.True(harness.Gateway.AcceptsCurrency("840"));
        Assert.True(harness.Gateway.AcceptsCurrency("978"));
        Assert.True(harness.Gateway.AcceptsCurrency("404"));
        Assert.False(harness.Gateway.AcceptsCurrency("826"));
        Assert.Throws<InvalidOperationException>(() => broken.Gateway.AcceptsCurrency("840"));
    }

    /// <summary>
    /// The payment methods, title and logo settings reach the request, each cleaned: spaces around a method name are
    /// dropped and the logo is sent in its canonical form.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithCheckoutSettings_SendsThemOnTheRequest()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [FlutterwaveConfigKeys.PaymentOptions] = " card , mpesa ",
            [FlutterwaveConfigKeys.CheckoutTitle] = "  Example Hosting  ",
            [FlutterwaveConfigKeys.CheckoutLogo] = "https://Panel.Example.com/logo.png",
        });
        ReplyToCreate(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        var root = body.RootElement;
        Assert.Equal("card,mpesa", root.GetProperty("payment_options").GetString());
        var customizations = root.GetProperty("customizations");
        Assert.Equal("Example Hosting", customizations.GetProperty("title").GetString());
        Assert.Equal("https://panel.example.com/logo.png", customizations.GetProperty("logo").GetString());
    }

    /// <summary>
    /// With the checkout settings empty the request carries no payment methods, title or logo, so Flutterwave keeps its
    /// own.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithoutCheckoutSettings_LeavesThemOutOfTheRequest()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        var root = body.RootElement;
        Assert.False(root.TryGetProperty("payment_options", out _));
        var customizations = root.GetProperty("customizations");
        Assert.False(customizations.TryGetProperty("title", out _));
        Assert.False(customizations.TryGetProperty("logo", out _));
    }

    /// <summary>
    /// A payment methods list that is not plain names, or a logo that is not one https address, is refused before
    /// anything is sent, and the message names the setting.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The setting value.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("payment_options", "card,,mpesa")]
    [InlineData("payment_options", "Card")]
    [InlineData("payment_options", "card,card")]
    [InlineData("payment_options", "card;mpesa")]
    [InlineData("checkout_logo", "http://panel.example.com/logo.png")]
    [InlineData("checkout_logo", "https://user:secret@panel.example.com/logo.png")]
    [InlineData("checkout_logo", "/logo.png")]
    public async Task CreatePaymentAsync_WithAnInvalidCheckoutSetting_RefusesBeforeAnyCall(string key, string value)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [key] = value });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));

        Assert.Contains(key, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", ex.Message, StringComparison.Ordinal);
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
