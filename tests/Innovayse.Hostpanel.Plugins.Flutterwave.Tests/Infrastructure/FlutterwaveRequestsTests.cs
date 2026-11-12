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
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(string? description)
    {
        return new PaymentInstruction(
            FlutterwaveSamples.OrderNumber, 1050, "https://panel.example.com/return", description, "en");
    }

    /// <summary>
    /// The payment body has exactly the members Flutterwave documents, under their exact names, with the amount as a
    /// decimal number and the lifetime of the checkout page.
    /// </summary>
    [Fact]
    public void CreatePayment_WithADescription_WritesTheDocumentedMembers()
    {
        var json = FlutterwaveRequests.CreatePayment(
            Instruction("Invoice 42"), FlutterwaveSamples.Reference, Dollar, GatewayHarness.CustomerEmail);

        using var body = JsonDocument.Parse(json);
        var root = body.RootElement;
        var names = root.EnumerateObject().Select(member => member.Name).ToArray();
        var expected = new[]
        {
            "tx_ref", "amount", "currency", "redirect_url", "customer", "configurations", "customizations",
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
    /// A missing or blank description leaves the customizations out of the body.
    /// </summary>
    /// <param name="description">The description.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreatePayment_WithoutADescription_LeavesTheCustomizationsOut(string? description)
    {
        var json = FlutterwaveRequests.CreatePayment(
            Instruction(description), FlutterwaveSamples.Reference, Dollar, GatewayHarness.CustomerEmail);

        using var body = JsonDocument.Parse(json);
        Assert.False(body.RootElement.TryGetProperty("customizations", out _));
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
        var json = FlutterwaveRequests.CreatePayment(
            Instruction(description), FlutterwaveSamples.Reference, Dollar, GatewayHarness.CustomerEmail);
        using var body = JsonDocument.Parse(json);
        return body.RootElement.GetProperty("customizations").GetProperty("description").GetString() ?? string.Empty;
    }
}
