using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// A refund as Flutterwave returns it, in the refund list and in the answer to creating a refund.
/// </summary>
/// <param name="Id">Flutterwave's refund id.</param>
/// <param name="TransactionId">The transaction the refund belongs to.</param>
/// <param name="Status">The status word, for example <c>completed</c>.</param>
/// <param name="AmountRefunded">The refunded amount in the currency of the transaction, a decimal number.</param>
/// <param name="Comment">The comment recorded on the refund.</param>
internal sealed record FlutterwaveRefundWire(
    [property: JsonPropertyName("id")] long? Id,
    [property: JsonPropertyName("transaction_id")] long? TransactionId,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("amount_refunded")] decimal? AmountRefunded,
    [property: JsonPropertyName("comment")] string? Comment)
{
    /// <summary>
    /// Converts the wire refund into the plugin's own refund, reading the status word into its enum here so only the
    /// parsed value travels on.
    /// </summary>
    /// <returns>The refund.</returns>
    public FlutterwaveRefund ToDomain()
    {
        return new FlutterwaveRefund(
            Id, TransactionId, FlutterwaveStatusWords.ParseRefund(Status), AmountRefunded, Comment);
    }
}
