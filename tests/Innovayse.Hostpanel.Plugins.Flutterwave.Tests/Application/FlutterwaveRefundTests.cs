using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Application;

/// <summary>
/// Refunds: what is read before anything is sent, how a retry is recognised, and what is refused.
/// </summary>
public sealed class FlutterwaveRefundTests
{
    /// <summary>
    /// A refund of 2.50 dollars, in minor units.
    /// </summary>
    private const long Amount = 250;

    /// <summary>
    /// Builds the refund the host asks for.
    /// </summary>
    /// <param name="alreadyRefunded">What the host has recorded as refunded before this refund.</param>
    /// <param name="refundId">The host's refund id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Instruction(
        long alreadyRefunded = 0,
        string refundId = FlutterwaveSamples.HostRefundId,
        long amountMinor = Amount)
    {
        return new RefundInstruction(FlutterwaveSamples.Reference, amountMinor, refundId, alreadyRefunded);
    }

    /// <summary>
    /// Sets up the fake to know the sample transaction, its refunds and the creation of a refund.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="transaction">The answer to the verification.</param>
    /// <param name="refunds">The answer to the refund list, or <see langword="null"/> for an empty list.</param>
    /// <param name="created">The answer to creating a refund, or <see langword="null"/> for an accepted one.</param>
    private static void Arrange(
        GatewayHarness harness,
        string? transaction = null,
        string? refunds = null,
        string? created = null)
    {
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.OK,
            transaction ?? FlutterwaveSamples.Transaction());
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyByIdPath,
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
    /// Counts the refunds the plugin created.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>How many refund calls were sent.</returns>
    private static int RefundsSent(GatewayHarness harness)
    {
        return harness.Handler.Count(HttpMethod.Post, FlutterwaveSamples.RefundPath);
    }

    /// <summary>
    /// A refund verifies the transaction, reads its refunds and only then creates the refund, with the exact decimal
    /// amount and a comment that names the host's refund id; the answer is Flutterwave's refund id.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithANewRefund_VerifiesListsAndThenRefunds()
    {
        var harness = new GatewayHarness();
        Arrange(harness);

        var id = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal("8612", id);
        var expectedCalls = new[]
        {
            "GET " + FlutterwaveSamples.VerifyPath,
            "GET " + FlutterwaveSamples.RefundsPath,
            "POST " + FlutterwaveSamples.RefundPath,
        };
        Assert.Equal(expectedCalls, harness.Handler.Requests.Select(r => r.Method + " " + r.Path).ToArray());
        Assert.Equal("?id=3091255", harness.Handler.Requests[1].Query);
        using var body = JsonDocument.Parse(harness.Handler.Requests[2].Body);
        Assert.Equal(2.5m, body.RootElement.GetProperty("amount").GetDecimal());
        Assert.Equal(FlutterwaveSamples.RefundComment, body.RootElement.GetProperty("comments").GetString());
    }

    /// <summary>
    /// A zero-decimal currency is refunded as a whole number.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_InACurrencyWithoutDecimals_SendsTheAmountAsIs()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.Currency] = "UGX" });
        Arrange(harness, FlutterwaveSamples.Transaction(amount: "15000", currency: "UGX"));

        await harness.Gateway.RefundAsync(Instruction(amountMinor: 7500), CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Last().Body);
        Assert.Equal(7500m, body.RootElement.GetProperty("amount").GetDecimal());
    }

    /// <summary>
    /// A retry finds the refund that carries the host's refund id in its comment, answers it and sends nothing.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnswersTheEarlierRefundOfARetry_ByItsComment()
    {
        var harness = new GatewayHarness();
        Arrange(harness, refunds: FlutterwaveSamples.RefundList(1, FlutterwaveSamples.RefundObject(id: 777)));

        var id = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal("777", id);
        Assert.Equal(0, RefundsSent(harness));
    }

    /// <summary>
    /// When the comment does not come back, a refunded total that already covers what the host recorded plus this
    /// refund means the refund happened: it is answered and nothing is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnswersTheEarlierRefundOfARetry_ByTheRefundedTotal()
    {
        var harness = new GatewayHarness();
        var refund = FlutterwaveSamples.RefundObject(id: 778, comment: null);
        Arrange(harness, refunds: FlutterwaveSamples.RefundList(1, refund));

        var id = await harness.Gateway.RefundAsync(Instruction(alreadyRefunded: 0), CancellationToken.None);

        Assert.Equal("778", id);
        Assert.Equal(0, RefundsSent(harness));
    }

    /// <summary>
    /// A different partial refund of the same amount is a new refund: the total of the earlier ones does not cover it
    /// on top of what the host recorded.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithASecondPartialRefund_SendsIt()
    {
        var harness = new GatewayHarness();
        var first = FlutterwaveSamples.RefundObject(id: 778, comment: "Hostpanel refund first");
        Arrange(harness, refunds: FlutterwaveSamples.RefundList(1, first));

        var id = await harness.Gateway.RefundAsync(Instruction(alreadyRefunded: Amount), CancellationToken.None);

        Assert.Equal("8612", id);
        Assert.Equal(1, RefundsSent(harness));
    }

    /// <summary>
    /// A refund that failed moved no money, so it neither counts nor is taken for the earlier try; the refund is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_SendsTheRefundAgain_WhenTheEarlierOneFailed()
    {
        var harness = new GatewayHarness();
        Arrange(harness, refunds: FlutterwaveSamples.RefundList(1, FlutterwaveSamples.RefundObject(status: "failed")));

        await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(1, RefundsSent(harness));
    }

    /// <summary>
    /// A retry is still answered once the transaction no longer reads as successful, as it may after a full refund.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnswersARetry_EvenWhenTheTransactionIsNoLongerSuccessful()
    {
        var harness = new GatewayHarness();
        Arrange(
            harness,
            FlutterwaveSamples.Transaction("refunded"),
            FlutterwaveSamples.RefundList(1, FlutterwaveSamples.RefundObject(id: 779)));

        var id = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal("779", id);
        Assert.Equal(0, RefundsSent(harness));
    }

    /// <summary>
    /// Flutterwave answers a transaction with no refunds with an error sentence; that is an empty list, and the refund
    /// is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WhenFlutterwaveSaysThereAreNoRefunds_ReadsAnEmptyList()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyPath, HttpStatusCode.OK, FlutterwaveSamples.Transaction());
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.RefundsPath,
            HttpStatusCode.BadRequest,
            FlutterwaveSamples.Error("Error: Refund Id Not Found"));
        harness.Handler.Reply(
            HttpMethod.Post, FlutterwaveSamples.RefundPath, HttpStatusCode.OK, FlutterwaveSamples.Refunded());

        await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(1, RefundsSent(harness));
    }

    /// <summary>
    /// Refunds spread over more than one page cannot be summed, so nothing is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_FailsClosed_WhenTheRefundsSpreadOverSeveralPages()
    {
        var harness = new GatewayHarness();
        Arrange(harness, refunds: FlutterwaveSamples.RefundList(2, FlutterwaveSamples.RefundObject(comment: null)));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.IncompleteRefundList, ex.Kind);
        Assert.Equal(0, RefundsSent(harness));
    }

    /// <summary>
    /// A refund list that cannot be read exactly, because a refund has a status nobody knows, no readable amount or no
    /// transaction, sends nothing.
    /// </summary>
    /// <param name="fault">Which part of the listed refund is unreadable.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(RefundFault.Status)]
    [InlineData(RefundFault.Amount)]
    [InlineData(RefundFault.Fraction)]
    [InlineData(RefundFault.Transaction)]
    public async Task RefundAsync_FailsClosed_WhenTheRefundTotalCannotBeRead(RefundFault fault)
    {
        var broken = fault switch
        {
            RefundFault.Status => FlutterwaveSamples.RefundObject(status: "something-new", comment: null),
            RefundFault.Amount => FlutterwaveSamples.RefundObject(amount: null, comment: null),
            RefundFault.Fraction => FlutterwaveSamples.RefundObject(amount: "2.505", comment: null),
            RefundFault.Transaction => FlutterwaveSamples.RefundObject(transactionId: null, comment: null),
            _ => throw new ArgumentOutOfRangeException(nameof(fault), fault, "The fault is not covered."),
        };
        var harness = new GatewayHarness();
        Arrange(harness, refunds: FlutterwaveSamples.RefundList(1, broken));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(0, RefundsSent(harness));
    }

    /// <summary>
    /// A refund that would take the refunded total above what the transaction holds is refused before anything is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WhenTheTotalWouldExceedThePaidAmount_Refuses()
    {
        var harness = new GatewayHarness();
        var earlier = FlutterwaveSamples.RefundObject(amount: "9", comment: "Hostpanel refund first");
        Arrange(harness, refunds: FlutterwaveSamples.RefundList(1, earlier));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(alreadyRefunded: 900), CancellationToken.None));

        Assert.Equal(0, RefundsSent(harness));
    }

    /// <summary>
    /// A refund that takes the total exactly to what the transaction holds is allowed.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WhenTheTotalReachesTheFullPaidAmount_Sends()
    {
        var harness = new GatewayHarness();
        var earlier = FlutterwaveSamples.RefundObject(amount: "8", comment: "Hostpanel refund first");
        Arrange(harness, refunds: FlutterwaveSamples.RefundList(1, earlier));

        await harness.Gateway.RefundAsync(Instruction(alreadyRefunded: 800, amountMinor: 250), CancellationToken.None);

        Assert.Equal(1, RefundsSent(harness));
    }

    /// <summary>
    /// A transaction Flutterwave does not know is refused: there is nothing to refund.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WhenTheTransactionIsUnknown_Refuses()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyPath,
            HttpStatusCode.NotFound,
            FlutterwaveSamples.Error("No transaction was found for this reference"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// An answer that is not for the reference asked for, or is in another currency, or has no id to refund by, is
    /// refused before the refunds are read.
    /// </summary>
    /// <param name="fault">Which part of the answer is wrong.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(AnswerFault.Reference)]
    [InlineData(AnswerFault.Currency)]
    [InlineData(AnswerFault.Id)]
    public async Task RefundAsync_WhenTheAnswerIsForAnotherTransaction_Refuses(AnswerFault fault)
    {
        var transaction = fault switch
        {
            AnswerFault.Reference => FlutterwaveSamples.Transaction(reference: "hp-OTHER"),
            AnswerFault.Currency => FlutterwaveSamples.Transaction(currency: "EUR"),
            AnswerFault.Id => FlutterwaveSamples.Transaction(id: null),
            _ => throw new ArgumentOutOfRangeException(nameof(fault), fault, "The fault is not covered."),
        };
        var harness = new GatewayHarness();
        Arrange(harness, transaction);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A transaction that is not paid, with no refund to answer, is refused: there is nothing to give back.
    /// </summary>
    /// <param name="amount">The amount literal in the answer, or <see langword="null"/> for none.</param>
    /// <param name="status">The status word in the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("10.5", "failed")]
    [InlineData("10.5", "pending")]
    [InlineData(null, "successful")]
    [InlineData("0", "successful")]
    [InlineData("10.505", "successful")]
    public async Task RefundAsync_WhenTheTransactionHoldsNoPaidAmount_Refuses(string? amount, string status)
    {
        var harness = new GatewayHarness();
        Arrange(harness, FlutterwaveSamples.Transaction(status, amount));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(0, RefundsSent(harness));
    }

    /// <summary>
    /// A refund that Flutterwave accepted but created as failed or in a state nobody knows is raised, never reported as
    /// done. The warning names the parsed status and the transaction, never Flutterwave's word, and neither the key nor
    /// the answer is in the message or the log.
    /// </summary>
    /// <param name="status">The status word of the refund Flutterwave created.</param>
    /// <param name="parsed">The name of the status the word reads as, which the warning carries.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed", "Failed")]
    [InlineData("something-new", "Unknown")]
    [InlineData("COMPLETED", "Unknown")]
    public async Task RefundAsync_WhenTheCreatedRefundFailed_RaisesIt(string status, string parsed)
    {
        var harness = new GatewayHarness();
        Arrange(harness, created: FlutterwaveSamples.Refunded(status: status));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.RefundNotDone, ex.Kind);
        Assert.DoesNotContain(GatewayHarness.SecretKey, ex.Message, StringComparison.Ordinal);
        var warning = Assert.Single(harness.Logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains(parsed, warning.Message, StringComparison.Ordinal);
        Assert.Contains(FlutterwaveSamples.TransactionId.ToString(), warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SecretKey, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(status, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A refusal by Flutterwave, such as an amount below its minimum, is raised with its status and nothing of the
    /// body.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WhenFlutterwaveRefuses_RaisesWithoutLeakingTheBody()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, FlutterwaveSamples.VerifyPath, HttpStatusCode.OK, FlutterwaveSamples.Transaction());
        harness.Handler.Reply(
            HttpMethod.Get, FlutterwaveSamples.RefundsPath, HttpStatusCode.OK, FlutterwaveSamples.RefundList(1));
        harness.Handler.Reply(
            HttpMethod.Post,
            FlutterwaveSamples.RefundPath,
            HttpStatusCode.BadRequest,
            FlutterwaveSamples.Error("Amount should be above NGN100"));

        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(400, ex.HttpStatus);
        Assert.DoesNotContain("NGN100", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A blank refund id, a negative recorded amount, an amount that is not above zero and a blank order id are refused
    /// before anything is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithAnUnusableInstruction_RefusesBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(Instruction(refundId: " "), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(Instruction(alreadyRefunded: -1), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(Instruction(amountMinor: 0), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(
                new RefundInstruction(" ", Amount, FlutterwaveSamples.HostRefundId, 0), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A key that does not suit the mode stops a refund before anything is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WhenTheKeyDoesNotSuitTheMode_RefusesBeforeAnyCall()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [FlutterwaveConfigKeys.Mode] = "live" });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The overload without a refund id cannot recognise a retry, so it always creates the refund, with the bare
    /// comment, even where refunds already exist.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithoutARefundId_AlwaysCreatesTheRefund()
    {
        var harness = new GatewayHarness();
        Arrange(harness, refunds: FlutterwaveSamples.RefundList(1, FlutterwaveSamples.RefundObject(comment: null)));

        var id = await harness.Gateway.RefundAsync(FlutterwaveSamples.Reference, Amount, CancellationToken.None);

        Assert.Equal("8612", id);
        using var body = JsonDocument.Parse(harness.Handler.Requests.Last().Body);
        Assert.Equal("Hostpanel refund", body.RootElement.GetProperty("comments").GetString());
    }

    /// <summary>
    /// A refund of a payment the host recorded the transaction id for verifies that exact transaction by its id, and
    /// never asks Flutterwave for the latest attempt of the reference.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithARecordedTransactionId_VerifiesThatTransactionById()
    {
        var harness = new GatewayHarness();
        Arrange(harness);

        var id = await harness.Gateway.RefundAsync(WithTransactionId("3091255"), CancellationToken.None);

        Assert.Equal("8612", id);
        var expectedCalls = new[]
        {
            "GET " + FlutterwaveSamples.VerifyByIdPath,
            "GET " + FlutterwaveSamples.RefundsPath,
            "POST " + FlutterwaveSamples.RefundPath,
        };
        Assert.Equal(expectedCalls, harness.Handler.Requests.Select(r => r.Method + " " + r.Path).ToArray());
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, FlutterwaveSamples.VerifyPath));
    }

    /// <summary>
    /// An answer to the verification by id that names another reference, another currency or another id is refused
    /// before the refunds are read.
    /// </summary>
    /// <param name="fault">Which part of the answer is wrong.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(AnswerFault.Reference)]
    [InlineData(AnswerFault.Currency)]
    [InlineData(AnswerFault.Id)]
    public async Task RefundAsync_WhenTheAnswerByIdIsForAnotherTransaction_Refuses(AnswerFault fault)
    {
        var transaction = fault switch
        {
            AnswerFault.Reference => FlutterwaveSamples.Transaction(reference: "hp-OTHER"),
            AnswerFault.Currency => FlutterwaveSamples.Transaction(currency: "EUR"),
            AnswerFault.Id => FlutterwaveSamples.Transaction(id: "999"),
            _ => throw new ArgumentOutOfRangeException(nameof(fault), fault, "The fault is not covered."),
        };
        var harness = new GatewayHarness();
        Arrange(harness, transaction);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(WithTransactionId("3091255"), CancellationToken.None));

        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A recorded transaction id that is not a positive whole number is refused before any call.
    /// </summary>
    /// <param name="recorded">The recorded value.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("30.9")]
    [InlineData("99999999999999999999")]
    public async Task RefundAsync_WithAnUnusableRecordedTransactionId_RefusesBeforeAnyCall(string recorded)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(WithTransactionId(recorded), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A recorded id Flutterwave does not know (404) is refused as an unknown transaction, and any other refusal of the
    /// verification by id, a 400 included, is raised and never read as "no transaction".
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WhenTheVerificationByIdFails_NeverSendsARefund()
    {
        var unknown = new GatewayHarness();
        unknown.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyByIdPath,
            HttpStatusCode.NotFound,
            FlutterwaveSamples.Error("No transaction was found"));
        var refused = new GatewayHarness();
        refused.Handler.Reply(
            HttpMethod.Get,
            FlutterwaveSamples.VerifyByIdPath,
            HttpStatusCode.BadRequest,
            FlutterwaveSamples.Error("Invalid request"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => unknown.Gateway.RefundAsync(WithTransactionId("3091255"), CancellationToken.None));
        var ex = await Assert.ThrowsAsync<FlutterwaveApiException>(
            () => refused.Gateway.RefundAsync(WithTransactionId("3091255"), CancellationToken.None));

        Assert.Equal(FlutterwaveFailureKind.Refused, ex.Kind);
        Assert.Equal(0, RefundsSent(unknown));
        Assert.Equal(0, RefundsSent(refused));
    }

    /// <summary>
    /// Builds the refund the host asks for when it recorded the transaction id of the payment.
    /// </summary>
    /// <param name="transactionId">The transaction id the host recorded.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction WithTransactionId(string transactionId)
    {
        return new RefundInstruction(
            FlutterwaveSamples.Reference, Amount, FlutterwaveSamples.HostRefundId, 0)
        {
            TransactionId = transactionId,
        };
    }
}
