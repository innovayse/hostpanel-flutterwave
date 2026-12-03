using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Infrastructure;

/// <summary>
/// The JSON bodies the plugin sends to Flutterwave, built from the typed request records.
/// </summary>
public sealed class FlutterwaveRequestsTests
{
    /// <summary>
    /// The United States dollar, which has two decimals.
    /// </summary>
    private static readonly FlutterwaveCurrency Dollar = FlutterwaveCurrencies.FromAlpha("USD")
        ?? throw new InvalidOperationException("USD is not a currency of the plugin.");

    /// <summary>
    /// Builds the instruction of a payment of 10.50 dollars.
    /// </summary>
    /// <param name="description">The description, or <see langword="null"/> for none.</param>
    /// <param name="payerName">The payer name, or <see langword="null"/> for none.</param>
    /// <param name="payerPhone">The payer phone, or <see langword="null"/> for none.</param>
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(
        string? description, string? payerName = null, string? payerPhone = null)
    {
        return new PaymentInstruction(
            FlutterwaveSamples.OrderNumber, 1050, "https://panel.example.com/return", description, "en")
        {
            PayerName = payerName,
            PayerPhone = payerPhone,
        };
    }

    /// <summary>
    /// Builds the payment body of an instruction for the sample reference, the dollar and the customer e-mail of the tests.
    /// </summary>
    /// <param name="instruction">The instruction.</param>
    /// <param name="checkout">The merchant's checkout settings; none when omitted.</param>
    /// <returns>The JSON body.</returns>
    private static string Payment(PaymentInstruction instruction, FlutterwaveCheckoutSettings? checkout = null)
    {
        return FlutterwaveRequests.CreatePayment(
            instruction,
            FlutterwaveSamples.Reference,
            Dollar,
            GatewayHarness.CustomerEmail,
            checkout ?? new FlutterwaveCheckoutSettings(null, null, null));
    }

    /// <summary>
    /// The payment body has exactly the members Flutterwave documents, under their exact names, with the amount as a
    /// decimal number and the lifetime of the checkout page.
    /// </summary>
    [Fact]
    public void CreatePayment_WithADescription_WritesTheDocumentedMembers()
    {
        var json = Payment(Instruction("Invoice 42"));

        using var body = JsonDocument.Parse(json);
        var root = body.RootElement;
        var names = root.EnumerateObject().Select(member => member.Name).ToArray();
        var expected = new[]
        {
            "tx_ref", "amount", "currency", "redirect_url", "customer", "configurations", "customizations", "meta",
        };
        Assert.Equal(expected, names);
        Assert.Equal(FlutterwaveSamples.Reference, root.GetProperty("tx_ref").GetString());
        Assert.Equal(JsonValueKind.Number, root.GetProperty("amount").ValueKind);
        Assert.Equal(10.5m, root.GetProperty("amount").GetDecimal());
        Assert.Equal("USD", root.GetProperty("currency").GetString());
        Assert.Equal("https://panel.example.com/return", root.GetProperty("redirect_url").GetString());
        Assert.Equal(GatewayHarness.CustomerEmail, root.GetProperty("customer").GetProperty("email").GetString());
        Assert.Equal(
            FlutterwaveSessions.LifetimeMinutes,
            root.GetProperty("configurations").GetProperty("session_duration").GetInt32());
        Assert.Equal("Invoice 42", root.GetProperty("customizations").GetProperty("description").GetString());
    }

    /// <summary>
    /// The amount is written with the scale of its currency: two decimals for the dollar, none for the Ugandan shilling.
    /// The text is pinned because a JSON reader would hide the scale.
    /// </summary>
    [Fact]
    public void CreatePayment_WritesTheAmountWithTheScaleOfTheCurrency()
    {
        var shilling = FlutterwaveCurrencies.FromAlpha("UGX")
            ?? throw new InvalidOperationException("UGX is not a currency of the plugin.");
        var checkout = new FlutterwaveCheckoutSettings(null, null, null);

        var dollars = Payment(Instruction(null));
        var shillings = FlutterwaveRequests.CreatePayment(
            Instruction(null), FlutterwaveSamples.Reference, shilling, GatewayHarness.CustomerEmail, checkout);

        Assert.Contains("\"amount\":10.50,", dollars);
        Assert.Contains("\"amount\":1050,", shillings);
    }

    /// <summary>
    /// A payment with no payer name and no payer phone, or only blank ones, sends the customer with the e-mail alone.
    /// </summary>
    /// <param name="name">The payer name.</param>
    /// <param name="phone">The payer phone.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData("", "   ")]
    [InlineData("  ", "")]
    public void CreatePayment_WithoutAPayerNameOrPhone_SendsOnlyTheEmail(string? name, string? phone)
    {
        var json = Payment(Instruction(null, name, phone));

        using var body = JsonDocument.Parse(json);
        var customer = body.RootElement.GetProperty("customer");
        Assert.Equal(new[] { "email" }, customer.EnumerateObject().Select(member => member.Name).ToArray());
    }

    /// <summary>
    /// The payer name and phone are sent trimmed under the names Flutterwave documents, each one alone or both
    /// together.
    /// </summary>
    /// <param name="name">The payer name.</param>
    /// <param name="phone">The payer phone.</param>
    /// <param name="expected">The member names the customer must carry.</param>
    [Theory]
    [InlineData(" Ada Lovelace ", null, "email,name")]
    [InlineData(null, " +233201234567 ", "email,phonenumber")]
    [InlineData("Ada Lovelace", "+233201234567", "email,name,phonenumber")]
    public void CreatePayment_WithAPayerNameOrPhone_SendsThemTrimmed(string? name, string? phone, string expected)
    {
        var json = Payment(Instruction(null, name, phone));

        using var body = JsonDocument.Parse(json);
        var customer = body.RootElement.GetProperty("customer");
        Assert.Equal(expected, string.Join(",", customer.EnumerateObject().Select(member => member.Name)));
        if (name is not null)
        {
            Assert.Equal("Ada Lovelace", customer.GetProperty("name").GetString());
        }

        if (phone is not null)
        {
            Assert.Equal("+233201234567", customer.GetProperty("phonenumber").GetString());
        }
    }

    /// <summary>
    /// A missing or blank description leaves the customizations out of the body.
    /// </summary>
    /// <param name="description">The description.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreatePayment_WithoutADescription_LeavesTheCustomizationsOut(string? description)
    {
        var json = Payment(Instruction(description));

        using var body = JsonDocument.Parse(json);
        Assert.False(body.RootElement.TryGetProperty("customizations", out _));
    }

    /// <summary>
    /// The payment methods the merchant chose are written as the <c>payment_options</c> text, between the lifetime of
    /// the page and its customizations.
    /// </summary>
    [Fact]
    public void CreatePayment_WithPaymentOptions_WritesThemAsOneText()
    {
        var json = Payment(
            Instruction("Invoice 42"), new FlutterwaveCheckoutSettings("card,mpesa", null, null));

        using var body = JsonDocument.Parse(json);
        var names = body.RootElement.EnumerateObject().Select(member => member.Name).ToArray();
        Assert.Equal("card,mpesa", body.RootElement.GetProperty("payment_options").GetString());
        Assert.Equal(
            new[]
            {
                "tx_ref", "amount", "currency", "redirect_url", "customer", "configurations", "payment_options",
                "customizations", "meta",
            },
            names);
    }

    /// <summary>
    /// The title and the logo join the description in the customizations, and a title that is too long is cut to the
    /// limit; a payment with a title and logo but no description still carries the customizations.
    /// </summary>
    [Fact]
    public void CreatePayment_WithATitleAndALogo_WritesThemInTheCustomizations()
    {
        var checkout = new FlutterwaveCheckoutSettings(
            null, new string('t', 300), "https://panel.example.com/logo.png");

        using var withDescription = JsonDocument.Parse(Payment(Instruction("Invoice 42"), checkout));
        using var withoutDescription = JsonDocument.Parse(Payment(Instruction(null), checkout));

        var customizations = withDescription.RootElement.GetProperty("customizations");
        Assert.Equal(FlutterwaveRequests.MaxTitleLength, customizations.GetProperty("title").GetString()?.Length);
        Assert.Equal("https://panel.example.com/logo.png", customizations.GetProperty("logo").GetString());
        Assert.Equal("Invoice 42", customizations.GetProperty("description").GetString());
        var bare = withoutDescription.RootElement.GetProperty("customizations");
        Assert.False(bare.TryGetProperty("description", out _));
        Assert.True(bare.TryGetProperty("title", out _));
        Assert.False(withoutDescription.RootElement.TryGetProperty("payment_options", out _));
    }

    /// <summary>
    /// A long description is cut to the length the plugin sends, and a description that fits is sent as it is, trimmed.
    /// </summary>
    [Fact]
    public void CreatePayment_WithALongDescription_CutsItToTheLimit()
    {
        var exact = new string('d', FlutterwaveRequests.MaxDescriptionLength);

        var cut = DescriptionSent(new string('d', 300));
        var kept = DescriptionSent("  " + exact + "  ");

        Assert.Equal(exact, cut);
        Assert.Equal(exact, kept);
    }

    /// <summary>
    /// A cut never splits a surrogate pair: when the limit falls between the two halves of a character, the whole
    /// character is dropped, so the text sent is always valid text.
    /// </summary>
    [Fact]
    public void CreatePayment_WhenTheLimitFallsInsideACharacter_DropsTheWholeCharacter()
    {
        const string emoji = "\U0001F600";
        var description = new string('d', FlutterwaveRequests.MaxDescriptionLength - 1) + emoji + "tail";

        var sent = DescriptionSent(description);

        Assert.Equal(new string('d', FlutterwaveRequests.MaxDescriptionLength - 1), sent);
        Assert.DoesNotContain(sent, character => char.IsSurrogate(character));
    }

    /// <summary>
    /// A character that ends exactly at the limit is kept whole.
    /// </summary>
    [Fact]
    public void CreatePayment_WhenACharacterEndsAtTheLimit_KeepsIt()
    {
        const string emoji = "\U0001F600";
        var description = new string('d', FlutterwaveRequests.MaxDescriptionLength - 2) + emoji + "tail";

        var sent = DescriptionSent(description);

        Assert.Equal(new string('d', FlutterwaveRequests.MaxDescriptionLength - 2) + emoji, sent);
    }

    /// <summary>
    /// The refund body carries the exact decimal amount and the comment under the names Flutterwave documents.
    /// </summary>
    [Fact]
    public void Refund_WithAnAmountAndAComment_WritesTheDocumentedMembers()
    {
        var json = FlutterwaveRequests.Refund(Dollar, 250, FlutterwaveSamples.RefundComment);

        using var body = JsonDocument.Parse(json);
        var root = body.RootElement;
        Assert.Equal(new[] { "amount", "comments" }, root.EnumerateObject().Select(m => m.Name).ToArray());
        Assert.Equal(2.5m, root.GetProperty("amount").GetDecimal());
        Assert.Equal(FlutterwaveSamples.RefundComment, root.GetProperty("comments").GetString());
    }

    /// <summary>
    /// An amount that is not above zero is refused rather than sent.
    /// </summary>
    [Fact]
    public void Refund_WithAnAmountThatIsNotPositive_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FlutterwaveRequests.Refund(Dollar, 0, "comment"));
    }

    /// <summary>
    /// Builds a payment body with a description and reads the description back.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <returns>The description as it is written in the body.</returns>
    private static string DescriptionSent(string description)
    {
        var json = Payment(Instruction(description));
        using var body = JsonDocument.Parse(json);
        return body.RootElement.GetProperty("customizations").GetProperty("description").GetString() ?? string.Empty;
    }
}
