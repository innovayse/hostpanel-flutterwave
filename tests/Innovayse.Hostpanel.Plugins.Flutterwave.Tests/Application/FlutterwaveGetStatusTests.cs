using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Application;

/// <summary>
/// Reading the state of a payment: what counts as paid and what stays pending.
/// </summary>
public sealed class FlutterwaveGetStatusTests
{
    /// <summary>
    /// A successful transaction is paid, with Flutterwave's transaction id, the exact amount in minor units and the
    /// numeric currency the host compares with the invoice, and the verification asks for the reference.
    /// </summary>
    /// <param name="amount">The amount literal in the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("10.5")]
    [InlineData("10.50")]
    [InlineData("\"10.50\"")]
    public async Task GetStatusAsync_WhenTheTransactionIsSuccessful_ReportsPaid(string amount)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.OK,
            FlutterwaveSamples.Transaction(amount: amount));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal("3091255", result.TransactionId);
        Assert.Equal(1050, result.AmountMinor);
        Assert.Equal("840", result.Currency);
        Assert.Equal("successful", result.RawStatus);
        Assert.Empty(harness.Logger.Entries);
        var sent = Assert.Single(harness.Handler.Requests);
        Assert.Equal(HttpMethod.Get, sent.Method);
        Assert.Equal("?tx_ref=" + FlutterwaveSamples.Reference, sent.Query);
    }

    /// <summary>
    /// A zero-decimal currency is reported to the minor unit without any scaling.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_InACurrencyWithoutDecimals_ReportsTheAmountAsIs()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.Currency] = "UGX" });
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.OK,
            FlutterwaveSamples.Transaction(amount: "1500", currency: "UGX"));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(1500, result.AmountMinor);
        Assert.Equal("800", result.Currency);
    }

    /// <summary>
    /// A transaction that is not successful, whatever the word, is pending and credits nothing: a failed attempt can be
    /// retried on the same checkout page, and a word nobody knows is never taken for success. No warning is logged,
    /// because the answer claims no payment.
    /// </summary>
    /// <param name="status">The Flutterwave status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed")]
    [InlineData("pending")]
    [InlineData("cancelled")]
    [InlineData("something-new")]
    public async Task GetStatusAsync_WhenTheStatusIsNotSuccessful_ReportsPending(string status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.OK,
            FlutterwaveSamples.Transaction(status));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Equal(status, result.RawStatus);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A successful transaction whose answer is not the one asked for, or carries no currency, an unknown or other
    /// currency, no id, or no usable amount, is never paid: it stays pending with a warning, because a payment must not
    /// be credited without a known positive amount in a known currency.
    /// </summary>
    /// <param name="amount">The amount literal in the answer, or <see langword="null"/> for none.</param>
    /// <param name="currency">The currency in the answer, or <see langword="null"/> for none.</param>
    /// <param name="reference">The <c>tx_ref</c> in the answer, or <see langword="null"/> for none.</param>
    /// <param name="id">The transaction id literal in the answer, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("10.5", null, FlutterwaveSamples.Reference, "3091255")]
    [InlineData("10.5", "XYZ", FlutterwaveSamples.Reference, "3091255")]
    [InlineData("10.5", "EUR", FlutterwaveSamples.Reference, "3091255")]
    [InlineData(null, "USD", FlutterwaveSamples.Reference, "3091255")]
    [InlineData("0", "USD", FlutterwaveSamples.Reference, "3091255")]
    [InlineData("-10.5", "USD", FlutterwaveSamples.Reference, "3091255")]
    [InlineData("10.505", "USD", FlutterwaveSamples.Reference, "3091255")]
    [InlineData("99999999999999999999999", "USD", FlutterwaveSamples.Reference, "3091255")]
    [InlineData("10.5", "USD", null, "3091255")]
    [InlineData("10.5", "USD", "hp-OTHER", "3091255")]
    [InlineData("10.5", "USD", FlutterwaveSamples.Reference, null)]
    [InlineData("10.5", "USD", FlutterwaveSamples.Reference, "0")]
    public async Task GetStatusAsync_WhenASuccessfulAnswerIsUnusable_KeepsItPendingWithAWarning(
        string? amount,
        string? currency,
        string? reference,
        string? id)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.OK,
            FlutterwaveSamples.Transaction("successful", amount, currency, reference, id));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(FlutterwaveSamples.Reference, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SecretKey, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A reference Flutterwave knows no transaction for is pending, not declined: a payment link the payer has not
    /// tried yet has no transaction, and declining it would let the host open a second session while the first can
    /// still be paid.
    /// </summary>
    /// <param name="status">The HTTP status Flutterwave answers with.</param>
    /// <param name="message">Flutterwave's sentence.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "Not found")]
    [InlineData(HttpStatusCode.BadRequest, "No transaction was found for this reference")]
    public async Task GetStatusAsync_WhenFlutterwaveKnowsNoTransaction_ReportsPending(
        HttpStatusCode status,
        string message)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, FlutterwaveSamples.VerifyPath, status, FlutterwaveSamples.Error(message));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.RawStatus);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
    }

    /// <summary>
    /// An amount that is not a number makes the answer unreadable, which is raised rather than guessed.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WhenTheAmountIsNotANumber_RaisesAnUnreadableAnswer()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.OK,
            FlutterwaveSamples.Transaction(amount: "\"abc\""));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.UnreadableAnswer, ex.Kind);
    }

    /// <summary>
    /// A refusal other than a missing transaction is raised, so the host asks again instead of reading it as an answer.
    /// </summary>
    /// <param name="status">The HTTP status Flutterwave answers with.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task GetStatusAsync_WhenFlutterwaveRefuses_RaisesWithTheStatus(HttpStatusCode status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyPath, status, FlutterwaveSamples.Error("Invalid secret key"));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.Refused, ex.Kind);
        Assert.Equal((int)status, ex.HttpStatus);
        Assert.DoesNotContain("Invalid secret key", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SecretKey, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A broken connection is raised as a transport failure, never read as a missing transaction.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WhenTheConnectionBreaks_RaisesATransportFailure()
    {
        var harness = new GatewayHarness();
        harness.Handler.Fail(
            HttpMethod.Get, FlutterwaveSamples.VerifyPath, new HttpRequestException("connection reset"));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.Transport, ex.Kind);
    }

    /// <summary>
    /// A blank gateway order id is refused before anything is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WithABlankOrderId_RefusesBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync(" ", CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
