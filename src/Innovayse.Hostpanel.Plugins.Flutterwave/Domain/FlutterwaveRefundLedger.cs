using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// <para>
/// Reads the refunds Flutterwave already holds for a transaction, so a retried refund is recognised. Flutterwave has no
/// idempotency key for a refund, so two things identify one:
/// </para>
/// <list type="number">
/// <item>
/// <description>
/// The host's refund id is written into the refund's comment, and a refund whose comment names the same id, exactly, is
/// the earlier try of this very refund.
/// </description>
/// </item>
/// <item>
/// <description>
/// Failing that, the total Flutterwave reports as refunded: when it already covers what the host has recorded as
/// refunded plus this refund, the refund happened and is not sent again. A refund made by hand in the Flutterwave
/// dashboard counts in that total, because it moved money back too.
/// </description>
/// </item>
/// </list>
/// <para>
/// A list that cannot be read exactly, because a refund names no transaction, no id, no readable amount or a status
/// this plugin does not know, is refused: with an unknown total, sending a refund could pay the payer twice.
/// </para>
/// </summary>
internal static class FlutterwaveRefundLedger
{
    /// <summary>
    /// The comment of every refund this plugin makes; the host's refund id follows it when there is one.
    /// </summary>
    private const string CommentLead = "Hostpanel refund";

    /// <summary>
    /// Writes the comment of a refund.
    /// </summary>
    /// <param name="refundId">
    /// The host's stable refund id, or <see langword="null"/> for a refund that has none.
    /// </param>
    /// <returns>The comment, which names the refund id when there is one.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="refundId"/> is empty or white space; only <see langword="null"/> means no refund id.
    /// </exception>
    public static string CommentFor(string? refundId)
    {
        if (refundId is null)
        {
            return CommentLead;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);
        return $"{CommentLead} {refundId}";
    }

    /// <summary>
    /// Tells whether a refund status is one that moved money back or has it on its way. A failed refund moved none, and
    /// a status nobody knows proves nothing.
    /// </summary>
    /// <param name="status">The parsed refund status.</param>
    /// <returns><see langword="true"/> for every status except failed and unknown.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="status"/> is not a defined status.</exception>
    public static bool IsAccepted(FlutterwaveRefundStatus status)
    {
        return status switch
        {
            FlutterwaveRefundStatus.Unknown or FlutterwaveRefundStatus.Failed => false,
            FlutterwaveRefundStatus.Completed
                or FlutterwaveRefundStatus.CompletedBankTransfer
                or FlutterwaveRefundStatus.CompletedMomo
                or FlutterwaveRefundStatus.CompletedMpgs
                or FlutterwaveRefundStatus.CompletedOffline
                or FlutterwaveRefundStatus.CompletedPreauth
                or FlutterwaveRefundStatus.PendingMomo
                or FlutterwaveRefundStatus.PendingBankTransfer
                or FlutterwaveRefundStatus.PendingMpgs
                or FlutterwaveRefundStatus.Processing => true,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "The status is not a defined status."),
        };
    }

    /// <summary>
    /// Maps a refund status to the state the host tracks. Only a status that says the money reached the payer is
    /// completed: the channel specific <c>completed-*</c> words. The plain <c>completed</c> word means the refund was
    /// initiated and awaits disbursement, so it stays pending, as do the pending words and processing. A word nobody
    /// knows is pending too, never completed, so the host keeps asking instead of closing a refund it cannot prove.
    /// </summary>
    /// <param name="status">The parsed refund status.</param>
    /// <returns>The state of the refund.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="status"/> is not a defined status.</exception>
    public static PaymentRefundState StateOf(FlutterwaveRefundStatus status)
    {
        return status switch
        {
            FlutterwaveRefundStatus.CompletedBankTransfer
                or FlutterwaveRefundStatus.CompletedMomo
                or FlutterwaveRefundStatus.CompletedMpgs
                or FlutterwaveRefundStatus.CompletedOffline
                or FlutterwaveRefundStatus.CompletedPreauth => PaymentRefundState.Completed,
            FlutterwaveRefundStatus.Failed => PaymentRefundState.Failed,
            FlutterwaveRefundStatus.Unknown
                or FlutterwaveRefundStatus.Completed
                or FlutterwaveRefundStatus.PendingMomo
                or FlutterwaveRefundStatus.PendingBankTransfer
                or FlutterwaveRefundStatus.PendingMpgs
                or FlutterwaveRefundStatus.Processing => PaymentRefundState.Pending,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "The status is not a defined status."),
        };
    }

    /// <summary>
    /// Works out what the refunds Flutterwave holds mean for the refund the host asks for.
    /// </summary>
    /// <param name="listed">The refunds Flutterwave listed for the transaction.</param>
    /// <param name="transactionId">The Flutterwave id of the transaction; refunds of any other one are ignored.</param>
    /// <param name="currency">The currency of the transaction, which its refunds are in.</param>
    /// <param name="refundId">
    /// The host's stable refund id of this refund, or <see langword="null"/> for a refund that cannot be recognised on
    /// a retry, which is then always a new one.
    /// </param>
    /// <param name="alreadyRefundedMinor">What the host has recorded as refunded before this refund.</param>
    /// <param name="amountMinor">The amount of this refund, in minor units.</param>
    /// <returns>The earlier refund this one stands for, if any, and the total that has gone back.</returns>
    /// <exception cref="InvalidOperationException">A refund in the list cannot be read exactly.</exception>
    public static FlutterwaveRefundHistory Read(
        IReadOnlyList<FlutterwaveRefund> listed,
        long transactionId,
        FlutterwaveCurrency currency,
        string? refundId,
        long alreadyRefundedMinor,
        long amountMinor)
    {
        var comment = refundId is null ? null : CommentFor(refundId);
        Int128 total = 0;
        FlutterwaveRefund? newest = null;
        FlutterwaveRefund? commented = null;
        foreach (var refund in listed)
        {
            if (refund.TransactionId is not { } owner)
            {
                throw Unreadable();
            }

            if (owner != transactionId || refund.Status == FlutterwaveRefundStatus.Failed)
            {
                continue;
            }

            if (!IsAccepted(refund.Status)
                || refund.Id is not { } id
                || FlutterwaveAmounts.ToMinor(refund.Amount, currency) is not { } minor)
            {
                throw Unreadable();
            }

            total += minor;
            newest = newest?.Id is { } newestId && newestId >= id ? newest : refund;
            if (comment is not null && string.Equals(refund.Comment, comment, StringComparison.Ordinal))
            {
                commented = commented?.Id is { } commentedId && commentedId >= id ? commented : refund;
            }
        }

        var coversThisRefund = refundId is not null && total >= (Int128)alreadyRefundedMinor + amountMinor;
        var earlier = commented ?? (coversThisRefund ? newest : null);
        return new FlutterwaveRefundHistory(
            earlier?.Id?.ToString(CultureInfo.InvariantCulture), earlier?.Status, total);
    }

    /// <summary>
    /// Builds the refusal for a refund list that cannot be summed. It names no refund, so nothing from Flutterwave's
    /// answer reaches the message.
    /// </summary>
    /// <returns>The exception to throw.</returns>
    private static InvalidOperationException Unreadable()
    {
        return new InvalidOperationException(
            "Flutterwave: the refunds of the transaction cannot be read exactly, so no refund is sent.");
    }
}
