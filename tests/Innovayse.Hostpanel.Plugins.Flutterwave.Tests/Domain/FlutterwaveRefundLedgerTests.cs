using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// Recognising a retried refund among the refunds Flutterwave already holds, and refusing a list that cannot be read.
/// </summary>
public sealed class FlutterwaveRefundLedgerTests
{
    /// <summary>
    /// The transaction every refund of the tests belongs to unless a test says otherwise.
    /// </summary>
    private const long Transaction = FlutterwaveSamples.TransactionId;

    /// <summary>
    /// The refund id of the host used by the tests.
    /// </summary>
    private const string HostRefundId = FlutterwaveSamples.HostRefundId;

    /// <summary>
    /// The United States dollar, which has two decimals.
    /// </summary>
    private static readonly FlutterwaveCurrency Dollar = FlutterwaveCurrencies.FromAlpha("USD")
        ?? throw new InvalidOperationException("USD is not a currency of the plugin.");

    /// <summary>
    /// Builds a refund of the tests' transaction.
    /// </summary>
    /// <param name="id">The refund id.</param>
    /// <param name="amount">The refunded amount in dollars.</param>
    /// <param name="comment">The comment on the refund.</param>
    /// <param name="status">The parsed status.</param>
    /// <returns>The refund.</returns>
    private static FlutterwaveRefund Refund(
        long id,
        decimal amount,
        string? comment = null,
        FlutterwaveRefundStatus status = FlutterwaveRefundStatus.Completed)
    {
        return new FlutterwaveRefund(id, Transaction, status, amount, comment);
    }

    /// <summary>
    /// Reads a list as the retry of the host refund, with nothing refunded before it and an amount of 2.50 dollars.
    /// </summary>
    /// <param name="refunds">The refunds Flutterwave lists.</param>
    /// <returns>What the list means for the refund.</returns>
    private static FlutterwaveRefundHistory Read(params FlutterwaveRefund[] refunds)
    {
        return FlutterwaveRefundLedger.Read(refunds, Transaction, Dollar, HostRefundId, 0, 250);
    }

    /// <summary>
    /// The comment names the host's refund id, and a refund without an id has the bare comment.
    /// </summary>
    [Fact]
    public void CommentFor_WithARefundId_NamesIt()
    {
        Assert.Equal(FlutterwaveSamples.RefundComment, FlutterwaveRefundLedger.CommentFor(HostRefundId));
        Assert.Equal("Hostpanel refund", FlutterwaveRefundLedger.CommentFor(null));
    }

    /// <summary>
    /// A blank refund id is refused, because it would protect nothing.
    /// </summary>
    /// <param name="refundId">The blank refund id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CommentFor_WithABlankRefundId_Throws(string refundId)
    {
        Assert.Throws<ArgumentException>(() => FlutterwaveRefundLedger.CommentFor(refundId));
    }

    /// <summary>
    /// Every status that moved money back or has it on its way is accepted; failed and unknown are not, and the table
    /// names every status there is.
    /// </summary>
    [Fact]
    public void IsAccepted_WithAnyStatus_CountsOnlyMoneyThatWentBack()
    {
        (FlutterwaveRefundStatus Status, bool Accepted)[] expected =
        [
            (FlutterwaveRefundStatus.Unknown, false),
            (FlutterwaveRefundStatus.Completed, true),
            (FlutterwaveRefundStatus.CompletedBankTransfer, true),
            (FlutterwaveRefundStatus.CompletedMomo, true),
            (FlutterwaveRefundStatus.CompletedMpgs, true),
            (FlutterwaveRefundStatus.CompletedOffline, true),
            (FlutterwaveRefundStatus.CompletedPreauth, true),
            (FlutterwaveRefundStatus.PendingMomo, true),
            (FlutterwaveRefundStatus.PendingBankTransfer, true),
            (FlutterwaveRefundStatus.PendingMpgs, true),
            (FlutterwaveRefundStatus.Processing, true),
            (FlutterwaveRefundStatus.Failed, false),
        ];

        Assert.Equal(Enum.GetValues<FlutterwaveRefundStatus>().Length, expected.Length);
        foreach (var (status, accepted) in expected)
        {
            Assert.Equal(accepted, FlutterwaveRefundLedger.IsAccepted(status));
        }
    }

    /// <summary>
    /// A status nobody defined is refused rather than answered, so a new member can never be accepted by accident.
    /// </summary>
    [Fact]
    public void IsAccepted_WithAnUndefinedStatus_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FlutterwaveRefundLedger.IsAccepted((FlutterwaveRefundStatus)99));
    }

    /// <summary>
    /// With no refunds there is no earlier refund and nothing has gone back.
    /// </summary>
    [Fact]
    public void Read_WithAnEmptyList_FindsNothing()
    {
        var history = Read();

        Assert.Null(history.EarlierRefundId);
        Assert.Equal((Int128)0, history.RefundedMinor);
    }

    /// <summary>
    /// A refund whose comment names the same host refund id is the earlier try of this refund, and the newest such
    /// refund is the one answered.
    /// </summary>
    [Fact]
    public void Read_WhenACommentNamesTheRefundId_FindsThatRefund()
    {
        var history = Read(
            Refund(10, 9.99m, "Hostpanel refund other"),
            Refund(11, 2.50m, FlutterwaveSamples.RefundComment),
            Refund(12, 2.50m, FlutterwaveSamples.RefundComment));

        Assert.Equal("12", history.EarlierRefundId);
        Assert.Equal((Int128)1499, history.RefundedMinor);
    }

    /// <summary>
    /// A refund of another host refund id for the same amount is not taken for this one while the total does not cover
    /// it.
    /// </summary>
    [Fact]
    public void Read_WhenAnotherHostRefundIsListed_DoesNotTakeItForThisOne()
    {
        var history = FlutterwaveRefundLedger.Read(
            [Refund(10, 2.50m, "Hostpanel refund 1b2c")], Transaction, Dollar, HostRefundId, 250, 250);

        Assert.Null(history.EarlierRefundId);
        Assert.Equal((Int128)250, history.RefundedMinor);
    }

    /// <summary>
    /// A refund that failed moved no money, so it is neither counted nor taken for the earlier try, even when it
    /// carries the host refund id.
    /// </summary>
    [Fact]
    public void Read_WhenTheRefundFailed_IgnoresIt()
    {
        var history = Read(Refund(11, 2.50m, FlutterwaveSamples.RefundComment, FlutterwaveRefundStatus.Failed));

        Assert.Null(history.EarlierRefundId);
        Assert.Equal((Int128)0, history.RefundedMinor);
    }

    /// <summary>
    /// Refunds of any other transaction are ignored, whatever they hold.
    /// </summary>
    [Fact]
    public void Read_WhenRefundsBelongToAnotherTransaction_IgnoresThem()
    {
        var other = new FlutterwaveRefund(
            20, Transaction + 1, FlutterwaveRefundStatus.Completed, 2.50m, FlutterwaveSamples.RefundComment);

        var history = Read(other);

        Assert.Null(history.EarlierRefundId);
        Assert.Equal((Int128)0, history.RefundedMinor);
    }

    /// <summary>
    /// With no comment to match, a refunded total that already covers what the host recorded plus this refund means the
    /// refund happened, and the newest refund is the answer.
    /// </summary>
    [Fact]
    public void Read_WithoutAComment_FallsBackToTheRefundedTotal()
    {
        var history = FlutterwaveRefundLedger.Read(
            [Refund(10, 1.00m), Refund(11, 3.00m)], Transaction, Dollar, HostRefundId, 150, 250);

        Assert.Equal("11", history.EarlierRefundId);
        Assert.Equal((Int128)400, history.RefundedMinor);
    }

    /// <summary>
    /// A refunded total one minor unit short of covering the refund leaves it a new refund.
    /// </summary>
    [Fact]
    public void Read_LeavesARefundNew_WhenTheTotalIsOneMinorUnitShort()
    {
        var history = FlutterwaveRefundLedger.Read([Refund(10, 3.99m)], Transaction, Dollar, HostRefundId, 150, 250);

        Assert.Null(history.EarlierRefundId);
        Assert.Equal((Int128)399, history.RefundedMinor);
    }

    /// <summary>
    /// A refund without a host refund id cannot be recognised on a retry, so even a covering total does not make it an
    /// earlier one.
    /// </summary>
    [Fact]
    public void Read_WithoutAHostRefundId_NeverRecognisesARetry()
    {
        var history = FlutterwaveRefundLedger.Read([Refund(10, 9.00m)], Transaction, Dollar, null, 0, 250);

        Assert.Null(history.EarlierRefundId);
        Assert.Equal((Int128)900, history.RefundedMinor);
    }

    /// <summary>
    /// A refund that names no transaction, no id, no readable amount or a status nobody knows makes the whole list
    /// unreadable, so nothing is sent on top of it.
    /// </summary>
    /// <param name="fault">Which part of the refund is unreadable.</param>
    [Theory]
    [InlineData(RefundFault.Transaction)]
    [InlineData(RefundFault.Id)]
    [InlineData(RefundFault.Amount)]
    [InlineData(RefundFault.Fraction)]
    [InlineData(RefundFault.Status)]
    public void Read_WhenARefundIsUnreadable_Throws(RefundFault fault)
    {
        const FlutterwaveRefundStatus done = FlutterwaveRefundStatus.Completed;
        var refund = fault switch
        {
            RefundFault.Transaction => new FlutterwaveRefund(10, null, done, 2.50m, null),
            RefundFault.Id => new FlutterwaveRefund(null, Transaction, done, 2.50m, null),
            RefundFault.Amount => new FlutterwaveRefund(10, Transaction, done, null, null),
            RefundFault.Fraction => new FlutterwaveRefund(10, Transaction, done, 2.505m, null),
            RefundFault.Status => new FlutterwaveRefund(10, Transaction, FlutterwaveRefundStatus.Unknown, 2.50m, null),
            _ => throw new ArgumentOutOfRangeException(nameof(fault), fault, "The fault is not defined."),
        };

        Assert.Throws<InvalidOperationException>(() => Read(refund));
    }

    /// <summary>
    /// Only a channel specific completed status says the money reached the payer; the plain completed word, every
    /// pending word, processing and a word nobody knows are pending, and failed is failed.
    /// </summary>
    /// <param name="status">The parsed status.</param>
    /// <param name="expected">The state the host tracks.</param>
    [Theory]
    [InlineData(FlutterwaveRefundStatus.CompletedBankTransfer, PaymentRefundState.Completed)]
    [InlineData(FlutterwaveRefundStatus.CompletedMomo, PaymentRefundState.Completed)]
    [InlineData(FlutterwaveRefundStatus.CompletedMpgs, PaymentRefundState.Completed)]
    [InlineData(FlutterwaveRefundStatus.CompletedOffline, PaymentRefundState.Completed)]
    [InlineData(FlutterwaveRefundStatus.CompletedPreauth, PaymentRefundState.Completed)]
    [InlineData(FlutterwaveRefundStatus.Completed, PaymentRefundState.Pending)]
    [InlineData(FlutterwaveRefundStatus.PendingMomo, PaymentRefundState.Pending)]
    [InlineData(FlutterwaveRefundStatus.PendingBankTransfer, PaymentRefundState.Pending)]
    [InlineData(FlutterwaveRefundStatus.PendingMpgs, PaymentRefundState.Pending)]
    [InlineData(FlutterwaveRefundStatus.Processing, PaymentRefundState.Pending)]
    [InlineData(FlutterwaveRefundStatus.Unknown, PaymentRefundState.Pending)]
    [InlineData(FlutterwaveRefundStatus.Failed, PaymentRefundState.Failed)]
    public void StateOf_WithAStatus_ReadsTheStateTheHostTracks(
        FlutterwaveRefundStatus status, PaymentRefundState expected)
    {
        Assert.Equal(expected, FlutterwaveRefundLedger.StateOf(status));
    }

    /// <summary>
    /// A value that is not a defined status is refused.
    /// </summary>
    [Fact]
    public void StateOf_WithAnUndefinedStatus_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FlutterwaveRefundLedger.StateOf((FlutterwaveRefundStatus)99));
    }
}
