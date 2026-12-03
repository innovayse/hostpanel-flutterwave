using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Application;

/// <summary>
/// Refunds that finish after the call that starts them: <c>StartRefundAsync</c> and <c>GetRefundStateAsync</c>.
/// </summary>
public sealed class FlutterwaveRefundStateTests
{
    /// <summary>
    /// A refund of 2.50 dollars, in minor units.
    /// </summary>
    private const long Amount = 250;

    /// <summary>
    /// Builds the refund the host asks for.
    /// </summary>
    /// <param name="currency">The numeric currency the host states, or <see langword="null"/> for none.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Instruction(string? currency = null)
    {
        return new RefundInstruction(FlutterwaveSamples.Reference, Amount, FlutterwaveSamples.HostRefundId, 0)
        {
            Currency = currency,
        };
    }

    /// <summary>
    /// Sets up the fake to know the sample transaction, its refunds and the creation of a refund.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="refunds">The answer to the refund list.</param>
    /// <param name="created">The answer to creating a refund, or <see langword="null"/> for the default one.</param>
    /// <param name="transaction">The answer to the verification, or <see langword="null"/> for the dollar sample.</param>
    private static void Arrange(
        GatewayHarness harness, string? refunds = null, string? created = null, string? transaction = null)
    {
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.OK,
            transaction ?? FlutterwaveSamples.Transaction());
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.RefundsPath,
            HttpStatusCode.OK,
            refunds ?? FlutterwaveSamples.RefundList(1));
        harness.Handler.Reply(
            HttpMethod.Post,
            FlutterwaveSamples.RefundPath,
            HttpStatusCode.OK,
            created ?? FlutterwaveSamples.Refunded());
    }

    /// <summary>
    /// A refund Flutterwave has only initiated is pending, and one whose money reached the payer is completed; the
    /// reference is Flutterwave's refund id either way.
    /// </summary>
    /// <param name="status">The status word of the created refund.</param>
    /// <param name="expected">The state the host tracks.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("completed", PaymentRefundState.Pending)]
    [InlineData("pending-momo", PaymentRefundState.Pending)]
    [InlineData("processing", PaymentRefundState.Pending)]
    [InlineData("completed-mpgs", PaymentRefundState.Completed)]
    [InlineData("completed-bank-transfer", PaymentRefundState.Completed)]
    public async Task StartRefundAsync_WithANewRefund_AnswersTheStateOfTheRefund(
        string status, PaymentRefundState expected)
    {
        var harness = new GatewayHarness();
        Arrange(harness, created: FlutterwaveSamples.Refunded(status: status));

        var result = await harness.Gateway.StartRefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(expected, result.State);
        Assert.Equal("8612", result.GatewayReference);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, FlutterwaveSamples.RefundPath));
    }

    /// <summary>
    /// A retry answers the earlier refund with the status Flutterwave lists for it now, and sends nothing.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_OnARetry_AnswersTheListedStateAndSendsNothing()
    {
        var harness = new GatewayHarness();
        Arrange(
            harness,
            FlutterwaveSamples.RefundList(1, FlutterwaveSamples.RefundObject(id: 777, status: "completed-mpgs")));

        var result = await harness.Gateway.StartRefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(PaymentRefundState.Completed, result.State);
        Assert.Equal("777", result.GatewayReference);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, FlutterwaveSamples.RefundPath));
    }

    /// <summary>
    /// A refund Flutterwave could not do is refused when it is created, as it is for the plain refund call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_WhenTheCreatedRefundFailed_Raises()
    {
        var harness = new GatewayHarness();
        Arrange(harness, created: FlutterwaveSamples.Refunded(status: "failed"));

        await Assert.ThrowsAnyAsync<Exception>(
            () => harness.Gateway.StartRefundAsync(Instruction(), CancellationToken.None));
    }

    /// <summary>
    /// The state of a started refund is read from the refund list of its transaction, whichever status word it holds,
    /// and nothing is created.
    /// </summary>
    /// <param name="status">The status word the list holds.</param>
    /// <param name="expected">The state the host tracks.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending-bank-transfer", PaymentRefundState.Pending)]
    [InlineData("completed-momo", PaymentRefundState.Completed)]
    [InlineData("failed", PaymentRefundState.Failed)]
    [InlineData("a-word-nobody-knows", PaymentRefundState.Pending)]
    public async Task GetRefundStateAsync_WithAListedRefund_AnswersItsState(string status, PaymentRefundState expected)
    {
        var harness = new GatewayHarness();
        Arrange(harness, FlutterwaveSamples.RefundList(1, FlutterwaveSamples.RefundObject(id: 8612, status: status)));

        var result = await harness.Gateway.GetRefundStateAsync(Instruction(), "8612", CancellationToken.None);

        Assert.Equal(expected, result.State);
        Assert.Equal("8612", result.GatewayReference);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, FlutterwaveSamples.RefundPath));
    }

    /// <summary>
    /// A reference that is not a refund id, and a refund the list does not hold for the transaction, are refused, so
    /// the host asks again and never closes a refund nobody can prove.
    /// </summary>
    /// <param name="reference">The reference the host passes.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("not-a-number")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("9999")]
    public async Task GetRefundStateAsync_WithAnUnknownReference_Raises(string reference)
    {
        var harness = new GatewayHarness();
        Arrange(harness, FlutterwaveSamples.RefundList(1, FlutterwaveSamples.RefundObject(id: 8612)));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetRefundStateAsync(Instruction(), reference, CancellationToken.None));
    }

    /// <summary>
    /// A refund of a payment in an additional currency names that currency, and a currency the plugin does not charge
    /// in is refused before any call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_InAnAdditionalCurrency_RefundsInThatCurrency()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [FlutterwaveConfigKeys.AdditionalCurrencies] = "UGX" });
        Arrange(harness, transaction: FlutterwaveSamples.Transaction(amount: "15000", currency: "UGX"));

        await harness.Gateway.StartRefundAsync(Instruction("800") with { AmountMinor = 7500 }, CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.StartRefundAsync(Instruction("978"), CancellationToken.None));

        using var body = JsonDocument.Parse(harness.Handler.Requests.Last().Body);
        Assert.Equal(7500m, body.RootElement.GetProperty("amount").GetDecimal());
    }
}
