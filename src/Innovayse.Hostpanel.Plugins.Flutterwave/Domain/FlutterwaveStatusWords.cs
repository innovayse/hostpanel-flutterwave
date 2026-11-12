using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Reads the status words Flutterwave writes into this plugin's enums. Each word is an exact, case-sensitive entry of
/// an explicit table: a word that is not in the table, whatever it resembles, is the unknown member, so a status
/// Flutterwave adds later or spells differently is never taken for a known one.
/// </summary>
internal static class FlutterwaveStatusWords
{
    /// <summary>
    /// The transaction status words this plugin tells apart, as the verification endpoint writes them.
    /// </summary>
    private static readonly Dictionary<string, FlutterwaveTransactionStatus> TransactionWords =
        new(StringComparer.Ordinal)
        {
            ["successful"] = FlutterwaveTransactionStatus.Successful,
            ["failed"] = FlutterwaveTransactionStatus.Failed,
        };

    /// <summary>
    /// The refund status words of the refunds guide, plus <c>failed</c> which the refund list accepts as a filter.
    /// </summary>
    private static readonly Dictionary<string, FlutterwaveRefundStatus> RefundWords =
        new(StringComparer.Ordinal)
        {
            ["completed"] = FlutterwaveRefundStatus.Completed,
            ["completed-bank-transfer"] = FlutterwaveRefundStatus.CompletedBankTransfer,
            ["completed-momo"] = FlutterwaveRefundStatus.CompletedMomo,
            ["completed-mpgs"] = FlutterwaveRefundStatus.CompletedMpgs,
            ["completed-offline"] = FlutterwaveRefundStatus.CompletedOffline,
            ["completed-preauth"] = FlutterwaveRefundStatus.CompletedPreauth,
            ["pending-momo"] = FlutterwaveRefundStatus.PendingMomo,
            ["pending-bank-transfer"] = FlutterwaveRefundStatus.PendingBankTransfer,
            ["pending-mpgs"] = FlutterwaveRefundStatus.PendingMpgs,
            ["processing"] = FlutterwaveRefundStatus.Processing,
            ["failed"] = FlutterwaveRefundStatus.Failed,
        };

    /// <summary>
    /// Reads the status word of a transaction.
    /// </summary>
    /// <param name="word">The word as Flutterwave sent it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The member the word names exactly, or <see cref="FlutterwaveTransactionStatus.Unknown"/> for any other word.
    /// </returns>
    public static FlutterwaveTransactionStatus ParseTransaction(string? word)
    {
        return word is not null && TransactionWords.TryGetValue(word, out var status)
            ? status
            : FlutterwaveTransactionStatus.Unknown;
    }

    /// <summary>
    /// Reads the status word of a refund.
    /// </summary>
    /// <param name="word">The word as Flutterwave sent it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The member the word names exactly, or <see cref="FlutterwaveRefundStatus.Unknown"/> for any other word.
    /// </returns>
    public static FlutterwaveRefundStatus ParseRefund(string? word)
    {
        return word is not null && RefundWords.TryGetValue(word, out var status)
            ? status
            : FlutterwaveRefundStatus.Unknown;
    }
}
