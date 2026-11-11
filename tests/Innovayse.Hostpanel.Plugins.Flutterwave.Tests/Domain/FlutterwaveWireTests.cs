using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// Reading Flutterwave's words into the plugin's enums.
/// </summary>
public sealed class FlutterwaveWireTests
{
    /// <summary>
    /// A hyphenated word reads into the member of the same name, in any case.
    /// </summary>
    /// <param name="word">The word as Flutterwave writes it.</param>
    /// <param name="expected">The name of the member it names.</param>
    [Theory]
    [InlineData("completed", "Completed")]
    [InlineData("completed-bank-transfer", "CompletedBankTransfer")]
    [InlineData("completed-mpgs", "CompletedMpgs")]
    [InlineData("pending-momo", "PendingMomo")]
    [InlineData("PROCESSING", "Processing")]
    [InlineData("failed", "Failed")]
    public void Parse_WithAHyphenatedWord_ReadsTheMember(string word, string expected)
    {
        Assert.Equal(expected, FlutterwaveWire.Parse(word, FlutterwaveRefundStatus.Unknown).ToString());
    }

    /// <summary>
    /// A word nobody knows, a number, a bare separator and a missing word read as the unknown member, so a status
    /// Flutterwave adds later is never taken for a known one.
    /// </summary>
    /// <param name="word">The word as Flutterwave writes it.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("2")]
    [InlineData("completed-something-new")]
    [InlineData("0")]
    public void Parse_WithAnUnknownWord_ReadsUnknown(string? word)
    {
        Assert.Equal(FlutterwaveRefundStatus.Unknown, FlutterwaveWire.Parse(word, FlutterwaveRefundStatus.Unknown));
    }

    /// <summary>
    /// Only the successful word of a transaction is told apart; every other word is the unknown member.
    /// </summary>
    [Fact]
    public void Parse_WithTransactionStatuses_TellsSuccessfulApart()
    {
        Assert.Equal(
            FlutterwaveTransactionStatus.Successful,
            FlutterwaveWire.Parse("successful", FlutterwaveTransactionStatus.Unknown));
        Assert.Equal(
            FlutterwaveTransactionStatus.Unknown,
            FlutterwaveWire.Parse("failed", FlutterwaveTransactionStatus.Unknown));
    }
}
