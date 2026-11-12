using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Application;

/// <summary>
/// Reading the state of a payment: what counts as paid, what stays pending while the session is open and what is
/// declined once it is over.
/// </summary>
public sealed class FlutterwaveGetStatusTests
{
    /// <summary>
    /// The age of a session at which it is over: the lifetime asked of Flutterwave and the settle margin.
    /// </summary>
    private static readonly TimeSpan SessionOver = TimeSpan.FromMinutes(20);

    /// <summary>
    /// Sets up the fake to answer the verification of the sample reference.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="status">The HTTP status to answer.</param>
    /// <param name="body">The JSON body to answer.</param>
    private static void ReplyToVerify(GatewayHarness harness, HttpStatusCode status, string body)
    {
        harness.Handler.Reply(HttpMethod.Get, FlutterwaveSamples.VerifyPath, status, body);
    }

    /// <summary>
    /// A successful transaction is paid, with Flutterwave's transaction id, the exact amount in minor units and the
    /// numeric currency the host compares with the invoice, and the verification asks for the reference.
    /// </summary>
    /// <param name="amount">The amount literal in the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("10.5")]
    [InlineData("10.50")]
    public async Task GetStatusAsync_WhenTheTransactionIsSuccessful_ReportsPaid(string amount)
    {
        var harness = new GatewayHarness();
        ReplyToVerify(harness, HttpStatusCode.OK, FlutterwaveSamples.Transaction(amount: amount));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal("3091255", result.TransactionId);
        Assert.Equal(1050, result.AmountMinor);
        Assert.Equal("840", result.Currency);
        Assert.Equal("Successful", result.RawStatus);
        Assert.Empty(harness.Logger.Entries);
        var sent = Assert.Single(harness.Handler.Requests);
        Assert.Equal(HttpMethod.Get, sent.Method);
        Assert.Equal("?tx_ref=" + FlutterwaveSamples.Reference, sent.Query);
    }

    /// <summary>
    /// A payment made on a session whose time has passed is still paid: a success is never undone by the age of the
    /// session.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WhenTheTransactionIsSuccessfulAfterTheSession_ReportsPaid()
    {
        var harness = new GatewayHarness();
        harness.Time.Advance(TimeSpan.FromDays(2));
        ReplyToVerify(harness, HttpStatusCode.OK, FlutterwaveSamples.Transaction());

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
    }

    /// <summary>
    /// A zero-decimal currency is reported to the minor unit without any scaling.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_InACurrencyWithoutDecimals_ReportsTheAmountAsIs()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.Currency] = "UGX" });
        ReplyToVerify(harness, HttpStatusCode.OK, FlutterwaveSamples.Transaction(amount: "1500", currency: "UGX"));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(1500, result.AmountMinor);
        Assert.Equal("800", result.Currency);
    }

    /// <summary>
    /// A failed transaction on a session that is still open is pending, because the payer can retry on the same
    /// checkout page. No warning is logged, because the answer claims no payment.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WhenTheTransactionFailedWithinTheSession_ReportsPending()
    {
        var harness = new GatewayHarness();
        harness.Time.Advance(SessionOver - TimeSpan.FromSeconds(1));
        ReplyToVerify(harness, HttpStatusCode.OK, FlutterwaveSamples.Transaction("failed"));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Equal("Failed", result.RawStatus);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A failed transaction once the session is over is declined: Flutterwave has closed the page, the payer can no
    /// longer retry, and nothing is credited.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WhenTheTransactionFailedAndTheSessionIsOver_ReportsDeclined()
    {
        var harness = new GatewayHarness();
        harness.Time.Advance(SessionOver);
        ReplyToVerify(harness, HttpStatusCode.OK, FlutterwaveSamples.Transaction("failed"));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Equal("Failed", result.RawStatus);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A transaction in a state that is not successful and not failed, whatever the word and however old the session,
    /// is pending and credits nothing: a word nobody knows is never taken for success and never for giving up. The raw
    /// status is the name of the parsed member, never Flutterwave's word.
    /// </summary>
    /// <param name="status">The Flutterwave status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending")]
    [InlineData("cancelled")]
    [InlineData("SUCCESSFUL")]
    [InlineData("Failed")]
    [InlineData("something-new")]
    public async Task GetStatusAsync_WhenTheStatusIsNotUnderstood_ReportsPendingEvenAfterTheSession(string status)
    {
        var harness = new GatewayHarness();
        harness.Time.Advance(TimeSpan.FromDays(2));
        ReplyToVerify(harness, HttpStatusCode.OK, FlutterwaveSamples.Transaction(status));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Equal("Unknown", result.RawStatus);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A successful transaction whose answer is not the one asked for, or carries no currency, an unknown, other or
    /// differently written currency, no id, or no usable amount, is never paid: it stays pending with a warning,
    /// because a payment must not be credited without a known positive amount in a known currency. It is not declined
    /// either, however old the session is.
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
    [InlineData("10.5", "usd", FlutterwaveSamples.Reference, "3091255")]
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
        harness.Time.Advance(TimeSpan.FromDays(2));
        ReplyToVerify(
            harness, HttpStatusCode.OK, FlutterwaveSamples.Transaction("successful", amount, currency, reference, id));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Equal("Successful", result.RawStatus);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(FlutterwaveSamples.Reference, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SecretKey, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A reference Flutterwave knows no transaction for is pending while its session is open, up to the last second
    /// before the lifetime and the settle margin have passed: a payment link the payer has not tried yet has no
    /// transaction.
    /// </summary>
    /// <param name="status">The HTTP status Flutterwave answers with.</param>
    /// <param name="message">Flutterwave's sentence.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "Not found")]
    [InlineData(HttpStatusCode.BadRequest, "No transaction was found for this reference")]
    public async Task GetStatusAsync_WhenFlutterwaveKnowsNoTransactionWithinTheSession_ReportsPending(
        HttpStatusCode status,
        string message)
    {
        var harness = new GatewayHarness();
        harness.Time.Advance(SessionOver - TimeSpan.FromSeconds(1));
        ReplyToVerify(harness, status, FlutterwaveSamples.Error(message));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Equal("NotFound", result.RawStatus);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
    }

    /// <summary>
    /// A reference Flutterwave knows no transaction for is declined once its session is over, which is what the host
    /// means by a session unknown to the gateway.
    /// </summary>
    /// <param name="status">The HTTP status Flutterwave answers with.</param>
    /// <param name="message">Flutterwave's sentence.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "Not found")]
    [InlineData(HttpStatusCode.BadRequest, "No transaction was found for this reference")]
    public async Task GetStatusAsync_WhenFlutterwaveKnowsNoTransactionAfterTheSession_ReportsDeclined(
        HttpStatusCode status,
        string message)
    {
        var harness = new GatewayHarness();
        harness.Time.Advance(SessionOver);
        ReplyToVerify(harness, status, FlutterwaveSamples.Error(message));

        var result = await harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Equal("NotFound", result.RawStatus);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
    }

    /// <summary>
    /// A reference that carries no session start, such as one this plugin did not issue, cannot be shown to be over,
    /// so it is never declined.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WhenTheReferenceCarriesNoStart_NeverDeclines()
    {
        var harness = new GatewayHarness();
        harness.Time.Advance(TimeSpan.FromDays(30));
        ReplyToVerify(harness, HttpStatusCode.NotFound, FlutterwaveSamples.Error("Not found"));

        var result = await harness.Gateway.GetStatusAsync("hp-INV-1001", CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
    }

    /// <summary>
    /// An amount that is not a number makes the answer unreadable, which is raised rather than guessed; a number
    /// written as text is not a number either.
    /// </summary>
    /// <param name="amount">The amount literal in the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("\"abc\"")]
    [InlineData("\"10.50\"")]
    public async Task GetStatusAsync_WhenTheAmountIsNotANumber_RaisesAnUnreadableAnswer(string amount)
    {
        var harness = new GatewayHarness();
        ReplyToVerify(harness, HttpStatusCode.OK, FlutterwaveSamples.Transaction(amount: amount));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.UnreadableAnswer, ex.Kind);
    }

    /// <summary>
    /// A refusal other than a missing transaction is raised, never read as an answer, so the host asks again; a rate
    /// limit and a failure on Flutterwave's side have kinds of their own.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WhenFlutterwaveRefuses_RaisesWithTheKindAndTheStatus()
    {
        (HttpStatusCode Status, FlutterwaveFailureKind Kind)[] cases =
        [
            (HttpStatusCode.InternalServerError, FlutterwaveFailureKind.ServerError),
            (HttpStatusCode.BadGateway, FlutterwaveFailureKind.ServerError),
            (HttpStatusCode.TooManyRequests, FlutterwaveFailureKind.RateLimited),
            (HttpStatusCode.Unauthorized, FlutterwaveFailureKind.Refused),
            (HttpStatusCode.BadRequest, FlutterwaveFailureKind.Refused),
        ];

        foreach (var (status, kind) in cases)
        {
            var harness = new GatewayHarness();
            ReplyToVerify(harness, status, FlutterwaveSamples.Error("Invalid secret key"));

            var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
                () => harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None));

            Assert.Equal(kind, ex.Kind);
            Assert.Equal((int)status, ex.HttpStatus);
            Assert.Equal($"Flutterwave verify transaction failed: HTTP {(int)status}.", ex.Message);
            Assert.DoesNotContain("Invalid secret key", ex.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(GatewayHarness.SecretKey, ex.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A broken connection is raised as a transport failure, never read as a missing transaction, and the text of the
    /// network exception reaches neither the exception nor the log.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WhenTheConnectionBreaks_RaisesATransportFailure()
    {
        var harness = new GatewayHarness();
        harness.Handler.Fail(
            HttpMethod.Get, FlutterwaveSamples.VerifyPath, new HttpRequestException("connection reset by 203.0.113.9"));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.DoesNotContain("203.0.113.9", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(harness.Logger.Entries, e => e.Message.Contains("203.0.113.9", StringComparison.Ordinal));
    }

    /// <summary>
    /// A call Flutterwave leaves unanswered for thirty seconds on the gateway's clock is raised as a transport failure
    /// and never read as declined, so the host asks again.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WhenNoAnswerComesForThirtySeconds_RaisesInsteadOfDeclining()
    {
        var harness = new GatewayHarness();
        harness.Time.Advance(SessionOver);
        harness.Handler.Hang(HttpMethod.Get, FlutterwaveSamples.VerifyPath);
        var pending = harness.Gateway.GetStatusAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        harness.Time.Advance(TimeSpan.FromSeconds(30));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(() => pending);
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
