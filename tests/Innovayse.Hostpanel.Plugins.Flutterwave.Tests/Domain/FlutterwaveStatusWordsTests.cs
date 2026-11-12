using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// Reading Flutterwave's status words into the plugin's enums: only the exact words of the tables are understood.
/// </summary>
public sealed class FlutterwaveStatusWordsTests
{
    /// <summary>
    /// Every refund word of the tables with the member it names.
    /// </summary>
    private static readonly (string Word, FlutterwaveRefundStatus Status)[] RefundWords =
    [
        ("completed", FlutterwaveRefundStatus.Completed),
        ("completed-bank-transfer", FlutterwaveRefundStatus.CompletedBankTransfer),
        ("completed-momo", FlutterwaveRefundStatus.CompletedMomo),
        ("completed-mpgs", FlutterwaveRefundStatus.CompletedMpgs),
        ("completed-offline", FlutterwaveRefundStatus.CompletedOffline),
        ("completed-preauth", FlutterwaveRefundStatus.CompletedPreauth),
        ("pending-momo", FlutterwaveRefundStatus.PendingMomo),
        ("pending-bank-transfer", FlutterwaveRefundStatus.PendingBankTransfer),
        ("pending-mpgs", FlutterwaveRefundStatus.PendingMpgs),
        ("processing", FlutterwaveRefundStatus.Processing),
        ("failed", FlutterwaveRefundStatus.Failed),
    ];

    /// <summary>
    /// A refund word of the table reads into the member it names.
    /// </summary>
    [Fact]
    public void ParseRefund_WithAWordOfTheTable_ReadsTheMember()
    {
        foreach (var (word, status) in RefundWords)
        {
            Assert.Equal(status, FlutterwaveStatusWords.ParseRefund(word));
        }
    }

    /// <summary>
    /// A word that only resembles one of the table, in another case, with other separators, with spaces or as a number,
    /// reads as the unknown member, so a status Flutterwave spells differently is never taken for a known one.
    /// </summary>
    /// <param name="word">The word as Flutterwave writes it.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("PROCESSING")]
    [InlineData("Completed")]
    [InlineData("completed_mpgs")]
    [InlineData("completedmpgs")]
    [InlineData("completed-MPGS")]
    [InlineData(" completed")]
    [InlineData("completed ")]
    [InlineData("-")]
    [InlineData("2")]
    [InlineData("0")]
    [InlineData("completed-something-new")]
    public void ParseRefund_WithAnyOtherWord_ReadsUnknown(string? word)
    {
        Assert.Equal(FlutterwaveRefundStatus.Unknown, FlutterwaveStatusWords.ParseRefund(word));
    }

    /// <summary>
    /// The successful and failed words of a transaction are told apart exactly.
    /// </summary>
    [Fact]
    public void ParseTransaction_WithTheWordsOfTheTable_ReadsTheirMembers()
    {
        Assert.Equal(FlutterwaveTransactionStatus.Successful, FlutterwaveStatusWords.ParseTransaction("successful"));
        Assert.Equal(FlutterwaveTransactionStatus.Failed, FlutterwaveStatusWords.ParseTransaction("failed"));
    }

    /// <summary>
    /// Any other word of a transaction, however it is spelled, reads as the unknown member: it is never paid and never
    /// failed.
    /// </summary>
    /// <param name="word">The word as Flutterwave writes it.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pending")]
    [InlineData("cancelled")]
    [InlineData("SUCCESSFUL")]
    [InlineData("Successful")]
    [InlineData("Failed")]
    [InlineData("success")]
    [InlineData(" successful")]
    [InlineData("something-new")]
    public void ParseTransaction_WithAnyOtherWord_ReadsUnknown(string? word)
    {
        Assert.Equal(FlutterwaveTransactionStatus.Unknown, FlutterwaveStatusWords.ParseTransaction(word));
    }
}
