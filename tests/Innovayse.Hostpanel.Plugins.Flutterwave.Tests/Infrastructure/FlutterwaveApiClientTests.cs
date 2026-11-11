using System.Net;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Infrastructure;

/// <summary>
/// The low-level client: authentication, paths and queries, how answers are read, and what failures reveal.
/// </summary>
public sealed class FlutterwaveApiClientTests
{
    /// <summary>
    /// Builds a client against a fake Flutterwave.
    /// </summary>
    /// <param name="handler">The fake Flutterwave.</param>
    /// <returns>The client.</returns>
    private static FlutterwaveApiClient CreateClient(FakeHttpMessageHandler handler)
    {
        var options = new FlutterwaveClientOptions(FlutterwaveMode.Test, GatewayHarness.SecretKey);
        return new FlutterwaveApiClient(new HttpClient(handler), options, NullLogger.Instance);
    }

    /// <summary>
    /// Every call carries the secret key as a bearer token and asks for JSON.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionAsync_OnAnyCall_AuthenticatesWithTheSecretKey()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyPath, HttpStatusCode.OK, FlutterwaveSamples.Transaction());

        var transaction = await CreateClient(handler)
            .FindTransactionAsync(FlutterwaveSamples.Reference, CancellationToken.None);

        var sent = Assert.Single(handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.SecretKey, sent.Headers["Authorization"]);
        Assert.Equal("application/json", sent.Headers["Accept"]);
        Assert.Equal("api.flutterwave.com", sent.Host);
        Assert.Equal(
            new FlutterwaveTransaction(3091255, FlutterwaveSamples.Reference, "successful", "USD", 10.5m),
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
    /// A transaction Flutterwave knows nothing about reads as no transaction, whether it answers 404 or a 400 that says
    /// so; any other 400 is a refusal.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionAsync_WhenFlutterwaveKnowsNone_ReturnsNull()
    {
        var missing = new FakeHttpMessageHandler();
        missing.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyPath, HttpStatusCode.NotFound, FlutterwaveSamples.Error("x"));
        var said = new FakeHttpMessageHandler();
        said.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.BadRequest,
            FlutterwaveSamples.Error("No transaction was found for this id"));
        var other = new FakeHttpMessageHandler();
        other.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.BadRequest,
            FlutterwaveSamples.Error("Invalid request"));

        Assert.Null(await CreateClient(missing).FindTransactionAsync("hp-1", CancellationToken.None));
        Assert.Null(await CreateClient(said).FindTransactionAsync("hp-1", CancellationToken.None));
        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => CreateClient(other).FindTransactionAsync("hp-1", CancellationToken.None));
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
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.Unauthorized,
            FlutterwaveSamples.Error("Invalid authorization key " + GatewayHarness.SecretKey));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => CreateClient(handler).FindTransactionAsync("hp-1", CancellationToken.None));

        Assert.Equal("Flutterwave verify transaction failed: HTTP 401.", ex.Message);
        Assert.DoesNotContain(GatewayHarness.SecretKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Invalid authorization key", ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A broken connection and a timeout are transport failures; a caller's own cancellation stays a cancellation.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Failure_WhenTheConnectionBreaksOrTheCallerCancels_TellsThemApart()
    {
        var broken = new FakeHttpMessageHandler();
        broken.Fail(HttpMethod.Get, FlutterwaveSamples.VerifyPath, new HttpRequestException("reset"));
        var slow = new FakeHttpMessageHandler();
        slow.Fail(HttpMethod.Get, FlutterwaveSamples.VerifyPath, new TaskCanceledException("timeout"));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var brokenEx = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => CreateClient(broken).FindTransactionAsync("hp-1", CancellationToken.None));
        var slowEx = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => CreateClient(slow).FindTransactionAsync("hp-1", CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(broken).FindTransactionAsync("hp-1", cancelled.Token));

        Assert.Equal(FlutterwaveFailureKind.Transport, brokenEx.Kind);
        Assert.Equal(FlutterwaveFailureKind.Transport, slowEx.Kind);
    }

    /// <summary>
    /// An answer that is not JSON, one that calls itself an error although the HTTP status is a success, and one with
    /// no data are failures, never an empty result.
    /// </summary>
    /// <param name="body">The body of the answer.</param>
    /// <param name="kind">The name of the expected kind of failure.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("<html>gateway error</html>", "UnreadableAnswer")]
    [InlineData("{\"status\":\"error\",\"message\":\"x\",\"data\":null}", "Refused")]
    [InlineData("{\"status\":\"success\",\"data\":null}", "UnreadableAnswer")]
    [InlineData("{\"status\":\"success\",\"data\":{\"amount\":\"ten\"}}", "UnreadableAnswer")]
    public async Task Read_WhenTheAnswerIsNotWhatTheCallPromises_RaisesAFailure(string body, string kind)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, FlutterwaveSamples.VerifyPath, HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => CreateClient(handler).FindTransactionAsync("hp-1", CancellationToken.None));

        Assert.Equal(kind, ex.Kind.ToString());
    }

    /// <summary>
    /// The refund list is read into the refunds of the plugin, with the amount as a decimal and the comment as written.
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
            new FlutterwaveRefund(5, 3091255, "completed-momo", 2.5m, FlutterwaveSamples.RefundComment),
            refund);
    }

    /// <summary>
    /// A refund list with no data, or over more than one page, is a failure: the total would be unknown.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_WithNoDataOrSeveralPages_RaisesAFailure()
    {
        var noData = new FakeHttpMessageHandler();
        noData.Reply(HttpMethod.Get, FlutterwaveSamples.RefundsPath, HttpStatusCode.OK, "{\"status\":\"success\"}");
        var paged = new FakeHttpMessageHandler();
        paged.Reply(
            HttpMethod.Get, FlutterwaveSamples.RefundsPath, HttpStatusCode.OK, FlutterwaveSamples.RefundList(3));

        var first = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => CreateClient(noData).ListRefundsAsync(1, CancellationToken.None));
        var second = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => CreateClient(paged).ListRefundsAsync(1, CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.UnreadableAnswer, first.Kind);
        Assert.Equal(FlutterwaveFailureKind.IncompleteRefundList, second.Kind);
    }

    /// <summary>
    /// The create answer is accepted only with an id and a status that moved money, and returns the refund id as text.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateRefundAsync_WhenAccepted_ReturnsTheRefundId()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post, FlutterwaveSamples.RefundPath, HttpStatusCode.OK, FlutterwaveSamples.Refunded(41));
        var usd = FlutterwaveCurrencies.FromAlpha("USD") ?? throw new InvalidOperationException("USD is missing.");

        var id = await CreateClient(handler).CreateRefundAsync(3091255, usd, 250, "comment", CancellationToken.None);

        Assert.Equal("41", id);
    }

    /// <summary>
    /// The options describe themselves without the key.
    /// </summary>
    [Fact]
    public void Options_WhenPrinted_DoNotShowTheKey()
    {
        var options = new FlutterwaveClientOptions(FlutterwaveMode.Live, "FLWSECK-live-VALUE-X");

        Assert.DoesNotContain("VALUE", options.ToString(), StringComparison.Ordinal);
        Assert.Contains("Live", options.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The options refuse a blank key.
    /// </summary>
    [Fact]
    public void Options_WithABlankKey_Throw()
    {
        Assert.Throws<ArgumentException>(() => new FlutterwaveClientOptions(FlutterwaveMode.Test, " "));
    }
}
