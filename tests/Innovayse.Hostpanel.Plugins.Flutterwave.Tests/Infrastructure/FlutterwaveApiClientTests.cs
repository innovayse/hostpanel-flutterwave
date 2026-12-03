using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Infrastructure;

/// <summary>
/// The low-level client: authentication, paths and queries, how answers are read, which answers are believed, and what
/// failures reveal.
/// </summary>
public sealed class FlutterwaveApiClientTests
{
    /// <summary>
    /// The text of a network exception, which a test asserts never leaks.
    /// </summary>
    private const string ConnectionDetail = "SECRET-CONNECTION-DETAIL-203.0.113.9";

    /// <summary>
    /// Builds a client against a fake Flutterwave.
    /// </summary>
    /// <param name="handler">The fake Flutterwave.</param>
    /// <param name="logger">The logger the client writes to; a silent one when omitted.</param>
    /// <param name="time">The clock the request timeout runs on; the system clock when omitted.</param>
    /// <returns>The client.</returns>
    private static FlutterwaveApiClient CreateClient(
        FakeHttpMessageHandler handler,
        ILogger? logger = null,
        TimeProvider? time = null)
    {
        var options = new FlutterwaveClientOptions(GatewayHarness.SecretKey);
        return new FlutterwaveApiClient(
            new HttpClient(handler),
            options,
            logger ?? NullLogger.Instance,
            new PluginHttp(time ?? TimeProvider.System));
    }

    /// <summary>
    /// Asks a client for the sample transaction.
    /// </summary>
    /// <param name="client">The client.</param>
    /// <returns>The transaction, or <see langword="null"/> when Flutterwave knows none.</returns>
    private static Task<FlutterwaveTransaction?> FindSampleAsync(FlutterwaveApiClient client)
    {
        return client.FindTransactionAsync(FlutterwaveSamples.Reference, CancellationToken.None);
    }

    /// <summary>
    /// Sets up a fake that answers the verification with a status and a body.
    /// </summary>
    /// <param name="status">The HTTP status to answer.</param>
    /// <param name="body">The body to answer.</param>
    /// <returns>The fake.</returns>
    private static FakeHttpMessageHandler Answering(HttpStatusCode status, string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, FlutterwaveSamples.VerifyPath, status, body);
        return handler;
    }

    /// <summary>
    /// Every call carries the secret key as a bearer token and asks for JSON, and the status word is read into the
    /// plugin's enum.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionAsync_OnAnyCall_AuthenticatesWithTheSecretKey()
    {
        var handler = Answering(HttpStatusCode.OK, FlutterwaveSamples.Transaction());

        var transaction = await FindSampleAsync(CreateClient(handler));

        var sent = Assert.Single(handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.SecretKey, sent.Headers["Authorization"]);
        Assert.Equal("application/json", sent.Headers["Accept"]);
        Assert.Equal("api.flutterwave.com", sent.Host);
        Assert.Equal(
            new FlutterwaveTransaction(
                3091255, FlutterwaveSamples.Reference, FlutterwaveTransactionStatus.Successful, "USD", 10.5m),
            transaction);
    }

    /// <summary>
    /// A reference with query characters is escaped and cannot change the query it is put in.
    /// </summary>
    [Fact]
    public void Endpoints_WithQueryCharactersInTheReference_EscapeThem()
    {
        Assert.Equal(
            "/v3/transactions/verify_by_reference?tx_ref=hp-a%26tx_ref%3Db%2Fc",
            FlutterwaveEndpoints.VerifyByReference("hp-a&tx_ref=b/c"));
        Assert.Equal("/v3/refunds?id=3091255", FlutterwaveEndpoints.RefundsOf(3091255));
        Assert.Equal("/v3/transactions/3091255/refund", FlutterwaveEndpoints.RefundOf(3091255));
    }

    /// <summary>
    /// A transaction Flutterwave knows nothing about reads as no transaction, whether it answers 404 or 400, whatever
    /// sentence the body carries: the kind comes from the status alone. Any other client error is a refusal.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionAsync_WhenFlutterwaveKnowsNone_ReturnsNull()
    {
        var missing = Answering(HttpStatusCode.NotFound, FlutterwaveSamples.Error("x"));
        var said = Answering(
            HttpStatusCode.BadRequest, FlutterwaveSamples.Error("No transaction was found for this id"));
        var reworded = Answering(HttpStatusCode.BadRequest, FlutterwaveSamples.Error("Nothing here"));
        var unreadable = Answering(HttpStatusCode.BadRequest, "<html>Bad request</html>");
        var denied = Answering(HttpStatusCode.Unauthorized, FlutterwaveSamples.Error("Invalid key"));

        Assert.Null(await FindSampleAsync(CreateClient(missing)));
        Assert.Null(await FindSampleAsync(CreateClient(said)));
        Assert.Null(await FindSampleAsync(CreateClient(reworded)));
        Assert.Null(await FindSampleAsync(CreateClient(unreadable)));
        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(() => FindSampleAsync(CreateClient(denied)));
        Assert.Equal(FlutterwaveFailureKind.Refused, ex.Kind);
    }

    /// <summary>
    /// A 400 on the refund list reads as a transaction with no refunds whatever sentence the body carries, while a 400
    /// on creating a refund stays a refusal, so a refused refund is never taken for an empty list.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_WhenFlutterwaveAnswers400_ReadsAnEmptyList()
    {
        var listed = new FakeHttpMessageHandler();
        listed.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.RefundsPath,
            HttpStatusCode.BadRequest,
            FlutterwaveSamples.Error("Reworded sentence"));
        var refused = new FakeHttpMessageHandler();
        refused.Reply(
            HttpMethod.Post,
            FlutterwaveSamples.RefundPath,
            HttpStatusCode.BadRequest,
            FlutterwaveSamples.Error("Amount too small"));
        var usd = FlutterwaveCurrencies.FromAlpha("USD") ?? throw new InvalidOperationException("USD is missing.");

        var refunds = await CreateClient(listed).ListRefundsAsync(
            FlutterwaveSamples.TransactionId, CancellationToken.None);
        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => CreateClient(refused).CreateRefundAsync(
                FlutterwaveSamples.TransactionId, usd, 250, FlutterwaveSamples.RefundComment, CancellationToken.None));

        Assert.Empty(refunds);
        Assert.Equal(FlutterwaveFailureKind.Refused, ex.Kind);
    }

    /// <summary>
    /// A failure reveals the operation, the kind and the HTTP status, and never the body, the key or the payer's data,
    /// in the message or in the text of the exception.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Failure_WhenTheAnswerCarriesSecrets_RevealsOnlyOperationKindAndStatus()
    {
        var handler = Answering(
            HttpStatusCode.Unauthorized,
            FlutterwaveSamples.Error("Invalid authorization key " + GatewayHarness.SecretKey));
        var logger = new CapturingLogger<FlutterwaveApiClient>();

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => FindSampleAsync(CreateClient(handler, logger)));

        Assert.Equal("Flutterwave verify transaction failed: HTTP 401.", ex.Message);
        Assert.DoesNotContain(GatewayHarness.SecretKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Invalid authorization key", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            logger.Entries, e => e.Message.Contains(GatewayHarness.SecretKey, StringComparison.Ordinal));
    }

    /// <summary>
    /// A rate limit, a failure on Flutterwave's side and any other refusal are told apart, each with the status and the
    /// same plain message.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Failure_WithDifferentStatuses_RaisesTheKindOfEach()
    {
        (HttpStatusCode Status, FlutterwaveFailureKind Kind)[] cases =
        [
            (HttpStatusCode.TooManyRequests, FlutterwaveFailureKind.RateLimited),
            (HttpStatusCode.InternalServerError, FlutterwaveFailureKind.ServerError),
            (HttpStatusCode.BadGateway, FlutterwaveFailureKind.ServerError),
            (HttpStatusCode.ServiceUnavailable, FlutterwaveFailureKind.ServerError),
            (HttpStatusCode.Unauthorized, FlutterwaveFailureKind.Refused),
            (HttpStatusCode.Forbidden, FlutterwaveFailureKind.Refused),
        ];

        foreach (var (status, kind) in cases)
        {
            var handler = Answering(status, FlutterwaveSamples.Error("x"));

            var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(() => FindSampleAsync(CreateClient(handler)));

            Assert.Equal(kind, ex.Kind);
            Assert.Equal((int)status, ex.HttpStatus);
            Assert.Equal($"Flutterwave verify transaction failed: HTTP {(int)status}.", ex.Message);
        }
    }

    /// <summary>
    /// Verifying by id is a GET of the id's own path with the bearer key and no query, and reads the answer like the
    /// verification by reference.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionByIdAsync_WithAKnownId_ReadsTheTransaction()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyByIdPath, HttpStatusCode.OK, FlutterwaveSamples.Transaction());

        var transaction = await CreateClient(handler).FindTransactionByIdAsync(
            FlutterwaveSamples.TransactionId, CancellationToken.None);

        Assert.Equal(FlutterwaveSamples.TransactionId, transaction?.Id);
        Assert.Equal(FlutterwaveSamples.Reference, transaction?.Reference);
        var sent = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, sent.Method);
        Assert.Equal(string.Empty, sent.Query);
        Assert.Equal("Bearer " + GatewayHarness.SecretKey, sent.Headers["Authorization"]);
    }

    /// <summary>
    /// A 404 for an id is no transaction, but a 400 is a refusal: only the verification by reference reads a 400 as
    /// "nothing there".
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionByIdAsync_WithAnUnknownId_ReadsOnlyA404AsNoTransaction()
    {
        var missing = new FakeHttpMessageHandler();
        missing.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyByIdPath, HttpStatusCode.NotFound, FlutterwaveSamples.Error("x"));
        var invalid = new FakeHttpMessageHandler();
        invalid.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyByIdPath, HttpStatusCode.BadRequest, FlutterwaveSamples.Error("x"));

        var none = await CreateClient(missing).FindTransactionByIdAsync(
            FlutterwaveSamples.TransactionId, CancellationToken.None);
        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => CreateClient(invalid).FindTransactionByIdAsync(
                FlutterwaveSamples.TransactionId, CancellationToken.None));

        Assert.Null(none);
        Assert.Equal(FlutterwaveFailureKind.Refused, ex.Kind);
        Assert.Equal("Flutterwave verify transaction by id failed: HTTP 400.", ex.Message);
    }

    /// <summary>
    /// A rate limit, a failure on Flutterwave's side and a redirect answer to the verification by id are told apart
    /// like those of every other call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionByIdAsync_WithOtherFailures_RaisesTheKindOfEach()
    {
        (HttpStatusCode Status, FlutterwaveFailureKind Kind)[] cases =
        [
            (HttpStatusCode.TooManyRequests, FlutterwaveFailureKind.RateLimited),
            (HttpStatusCode.InternalServerError, FlutterwaveFailureKind.ServerError),
            (HttpStatusCode.TemporaryRedirect, FlutterwaveFailureKind.RedirectedAway),
        ];

        foreach (var (status, kind) in cases)
        {
            var handler = new FakeHttpMessageHandler();
            handler.Reply(HttpMethod.Get, FlutterwaveSamples.VerifyByIdPath, status, FlutterwaveSamples.Error("x"));

            var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
                () => CreateClient(handler).FindTransactionByIdAsync(
                    FlutterwaveSamples.TransactionId, CancellationToken.None));

            Assert.Equal(kind, ex.Kind);
        }
    }

    /// <summary>
    /// A broken connection is a transport failure that carries no inner exception, so neither its message nor its text
    /// reaches the exception, whose text is plain; the warning names the kind of fault only.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Failure_WhenTheConnectionBreaks_RaisesATransportFailureThatLeaksNothing()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Fail(HttpMethod.Get, FlutterwaveSamples.VerifyPath, new HttpRequestException(ConnectionDetail));
        var logger = new CapturingLogger<FlutterwaveApiClient>();

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => FindSampleAsync(CreateClient(handler, logger)));

        Assert.Equal(FlutterwaveFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.Equal("Flutterwave verify transaction failed: no usable response.", ex.Message);
        Assert.DoesNotContain(ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SecretKey, ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains(nameof(PluginHttpFault.Transport), warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ConnectionDetail, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A cancellation by the caller stays a cancellation: it is not turned into a failure and not logged.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Failure_WhenTheCallerCancels_StaysACancellation()
    {
        var handler = Answering(HttpStatusCode.OK, FlutterwaveSamples.Transaction());
        var logger = new CapturingLogger<FlutterwaveApiClient>();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(handler, logger).FindTransactionAsync(FlutterwaveSamples.Reference, cancelled.Token));

        Assert.Empty(logger.Entries);
    }

    /// <summary>
    /// A call Flutterwave leaves unanswered for thirty seconds on the client's clock is raised as a transport failure
    /// with a warning that names the operation, and the exception is plain.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionAsync_NoAnswerForThirtySeconds_RaisesATransportFailureAndWarns()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Hang(HttpMethod.Get, FlutterwaveSamples.VerifyPath);
        var logger = new CapturingLogger<FlutterwaveApiClient>();
        var time = new FakeTimeProvider();
        var pending = FindSampleAsync(CreateClient(handler, logger, time));

        time.Advance(TimeSpan.FromSeconds(30));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(() => pending);
        Assert.Equal(FlutterwaveFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.DoesNotContain(GatewayHarness.SecretKey, ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("timed out", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A call that has waited less than thirty seconds on the client's clock is still waiting, and one more second
    /// makes it a timeout: the timer runs on the injected clock, not on the real one.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionAsync_NoAnswerYetBeforeThirtySeconds_KeepsWaiting()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Hang(HttpMethod.Get, FlutterwaveSamples.VerifyPath);
        var time = new FakeTimeProvider();
        var pending = FindSampleAsync(CreateClient(handler, time: time));

        time.Advance(TimeSpan.FromSeconds(29));

        Assert.False(pending.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(1));
        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(() => pending);
        Assert.Equal(FlutterwaveFailureKind.Transport, ex.Kind);
    }

    /// <summary>
    /// An answer that is not JSON, one that calls itself an error although the HTTP status is a success, one whose
    /// status word is not exactly <c>success</c>, one whose member names differ in case, and one with no data are
    /// failures, never an empty result.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Read_WhenTheAnswerIsNotWhatTheCallPromises_RaisesAFailure()
    {
        (string Body, FlutterwaveFailureKind Kind)[] cases =
        [
            ("<html>gateway error</html>", FlutterwaveFailureKind.UnreadableAnswer),
            ("{\"status\":\"error\",\"message\":\"x\",\"data\":null}", FlutterwaveFailureKind.Refused),
            ("{\"status\":\"SUCCESS\",\"data\":{\"amount\":1}}", FlutterwaveFailureKind.Refused),
            ("{\"STATUS\":\"success\",\"data\":{\"amount\":1}}", FlutterwaveFailureKind.Refused),
            ("{\"status\":\"success\",\"DATA\":{\"amount\":1}}", FlutterwaveFailureKind.UnreadableAnswer),
            ("{\"status\":\"success\",\"data\":null}", FlutterwaveFailureKind.UnreadableAnswer),
            ("{\"status\":\"success\",\"data\":{\"amount\":\"ten\"}}", FlutterwaveFailureKind.UnreadableAnswer),
            ("{\"status\":\"success\",\"data\":{\"amount\":\"10.5\"}}", FlutterwaveFailureKind.UnreadableAnswer),
            ("{\"status\":\"success\",\"data\":{\"id\":\"3091255\"}}", FlutterwaveFailureKind.UnreadableAnswer),
        ];

        foreach (var (body, kind) in cases)
        {
            var handler = Answering(HttpStatusCode.OK, body);

            var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(() => FindSampleAsync(CreateClient(handler)));

            Assert.Equal(kind, ex.Kind);
            Assert.Null(ex.InnerException);
            Assert.DoesNotContain("gateway error", ex.ToString(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The refund list is read into the refunds of the plugin, with the status read into its enum, the amount as a
    /// decimal and the comment as written.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_WithOneRefund_ReadsItsFields()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.RefundsPath,
            HttpStatusCode.OK,
            FlutterwaveSamples.RefundList(1, FlutterwaveSamples.RefundObject(id: 5, status: "completed-momo")));
        var client = CreateClient(handler);

        var refunds = await client.ListRefundsAsync(FlutterwaveSamples.TransactionId, CancellationToken.None);

        var refund = Assert.Single(refunds);
        Assert.Equal(
            new FlutterwaveRefund(
                5, 3091255, FlutterwaveRefundStatus.CompletedMomo, 2.5m, FlutterwaveSamples.RefundComment),
            refund);
    }

    /// <summary>
    /// A refund list with no data, over more than one page, or that does not say how many pages it has, is a failure:
    /// the total would be unknown.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_WithNoDataSeveralPagesOrNoPageCount_RaisesAFailure()
    {
        (string Body, FlutterwaveFailureKind Kind)[] cases =
        [
            ("{\"status\":\"success\"}", FlutterwaveFailureKind.UnreadableAnswer),
            (FlutterwaveSamples.RefundList(3), FlutterwaveFailureKind.IncompleteRefundList),
            ("{\"status\":\"success\",\"data\":[]}", FlutterwaveFailureKind.IncompleteRefundList),
            ("{\"status\":\"success\",\"meta\":{},\"data\":[]}", FlutterwaveFailureKind.IncompleteRefundList),
            (
                "{\"status\":\"success\",\"meta\":{\"page_info\":{}},\"data\":[]}",
                FlutterwaveFailureKind.IncompleteRefundList),
        ];

        foreach (var (body, kind) in cases)
        {
            var handler = new FakeHttpMessageHandler();
            handler.Reply(HttpMethod.Get, FlutterwaveSamples.RefundsPath, HttpStatusCode.OK, body);

            var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
                () => CreateClient(handler).ListRefundsAsync(1, CancellationToken.None));

            Assert.Equal(kind, ex.Kind);
        }
    }

    /// <summary>
    /// A list that says it fits on one page is complete, empty or not.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_WithAnEmptyPageOfOne_ReturnsAnEmptyList()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, FlutterwaveSamples.RefundsPath, HttpStatusCode.OK, FlutterwaveSamples.RefundList(1));

        var refunds = await CreateClient(handler).ListRefundsAsync(1, CancellationToken.None);

        Assert.Empty(refunds);
    }

    /// <summary>
    /// The create answer is accepted only with an id and a status that moved money, and returns the refund id as text.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateRefundAsync_WhenAccepted_ReturnsTheRefund()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post, FlutterwaveSamples.RefundPath, HttpStatusCode.OK, FlutterwaveSamples.Refunded(41));
        var usd = FlutterwaveCurrencies.FromAlpha("USD") ?? throw new InvalidOperationException("USD is missing.");

        var refund = await CreateClient(handler).CreateRefundAsync(
            3091255, usd, 250, "comment", CancellationToken.None);

        Assert.Equal(41, refund.Id);
    }

    /// <summary>
    /// An answer longer than the limit is refused whatever its status and whether or not it announces its length. The
    /// body is otherwise a good transaction, so only its size can make the client refuse it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionAsync_AnswerOverTheLimit_RaisesAnUnreadableAnswer()
    {
        var body = FlutterwaveSamples.PadTo(
            FlutterwaveSamples.Transaction(), FlutterwaveApiClient.MaxResponseBytes + 1);
        HttpStatusCode[] statuses = [HttpStatusCode.OK, HttpStatusCode.InternalServerError];

        foreach (var status in statuses)
        {
            foreach (var announcesLength in new[] { true, false })
            {
                var handler = new FakeHttpMessageHandler();
                handler.ReplyWith(
                    HttpMethod.Get,
                    FlutterwaveSamples.VerifyPath,
                    new FakeReply(status, body, AnnouncesLength: announcesLength));

                var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
                    () => FindSampleAsync(CreateClient(handler)));

                Assert.Equal(FlutterwaveFailureKind.UnreadableAnswer, ex.Kind);
                Assert.Equal((int)status, ex.HttpStatus);
            }
        }
    }

    /// <summary>
    /// An answer exactly as long as the limit is still read, whether or not it announces its length.
    /// </summary>
    /// <param name="announcesLength">Whether the answer announces the length of its body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FindTransactionAsync_AnswerAtTheLimit_IsRead(bool announcesLength)
    {
        var body = FlutterwaveSamples.PadTo(FlutterwaveSamples.Transaction(), FlutterwaveApiClient.MaxResponseBytes);
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            new FakeReply(HttpStatusCode.OK, body, AnnouncesLength: announcesLength));

        var transaction = await FindSampleAsync(CreateClient(handler));

        Assert.Equal(3091255, transaction?.Id);
    }

    /// <summary>
    /// An answer that says it came from another host, another port or over plain http, as after a redirect, is never
    /// read or believed, though its body is a good transaction.
    /// </summary>
    /// <param name="finalAddress">The address the answer says it came from.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("https://evil.example.test/v3/transactions/verify_by_reference")]
    [InlineData("https://api.flutterwave.com.evil.example.test/v3/transactions/verify_by_reference")]
    [InlineData("https://checkout.flutterwave.com/v3/transactions/verify_by_reference")]
    [InlineData("https://api.flutterwave.com:8443/v3/transactions/verify_by_reference")]
    [InlineData("http://api.flutterwave.com/v3/transactions/verify_by_reference")]
    public async Task FindTransactionAsync_AnswerFromAnotherAddress_RaisesRedirectedAway(string finalAddress)
    {
        var handler = new FakeHttpMessageHandler();
        var logger = new CapturingLogger<FlutterwaveApiClient>();
        handler.ReplyWith(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            new FakeReply(HttpStatusCode.OK, FlutterwaveSamples.Transaction(), FinalUri: new Uri(finalAddress)));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => FindSampleAsync(CreateClient(handler, logger)));

        Assert.Equal(FlutterwaveFailureKind.RedirectedAway, ex.Kind);
        Assert.Equal(200, ex.HttpStatus);
        Assert.DoesNotContain(GatewayHarness.SecretKey, ex.ToString(), StringComparison.Ordinal);
        Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>
    /// A redirect answer is a failure, never followed or read, even when it says it came from the right host.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionAsync_RedirectAnswer_RaisesRedirectedAway()
    {
        HttpStatusCode[] statuses =
        [
            HttpStatusCode.MovedPermanently,
            HttpStatusCode.Found,
            HttpStatusCode.TemporaryRedirect,
            HttpStatusCode.PermanentRedirect,
        ];

        foreach (var status in statuses)
        {
            var handler = Answering(status, FlutterwaveSamples.Transaction());

            var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(() => FindSampleAsync(CreateClient(handler)));

            Assert.Equal(FlutterwaveFailureKind.RedirectedAway, ex.Kind);
            Assert.Equal((int)status, ex.HttpStatus);
        }
    }

    /// <summary>
    /// The HTTP client the plugin sends on does not follow a redirect, which is the rule a host of 3.7.0 or later keeps
    /// for the client it gives a payment plugin; the SDK contract check proves it against a local listener.
    /// </summary>
    /// <returns>A task that completes when the check has run.</returns>
    [Fact]
    public async Task HttpClient_RedirectAnswer_IsNotFollowed()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }));
    }

    /// <summary>
    /// An answer that does not say which request it answers cannot be vouched for, so it is refused.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionAsync_AnswerWithoutItsRequest_RaisesRedirectedAway()
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            new FakeReply(HttpStatusCode.OK, FlutterwaveSamples.Transaction(), KnowsItsRequest: false));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(() => FindSampleAsync(CreateClient(handler)));

        Assert.Equal(FlutterwaveFailureKind.RedirectedAway, ex.Kind);
    }

    /// <summary>
    /// The options describe themselves without the key.
    /// </summary>
    [Fact]
    public void Options_WhenPrinted_DoNotShowTheKey()
    {
        var options = new FlutterwaveClientOptions("FLWSECK-live-VALUE-X");

        Assert.DoesNotContain("VALUE", options.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("FLWSECK", options.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The options refuse a blank key.
    /// </summary>
    [Fact]
    public void Options_WithABlankKey_Throw()
    {
        Assert.Throws<ArgumentException>(() => new FlutterwaveClientOptions(" "));
    }
}
