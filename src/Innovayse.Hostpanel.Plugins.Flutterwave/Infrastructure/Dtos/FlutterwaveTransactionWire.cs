using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// A transaction as the verification endpoint returns it.
/// </summary>
/// <param name="Id">Flutterwave's own transaction id.</param>
/// <param name="Reference">The merchant's <c>tx_ref</c>.</param>
/// <param name="Status">The status word, for example <c>successful</c>.</param>
/// <param name="Currency">The alphabetic currency code.</param>
/// <param name="Amount">The amount in the currency itself, a decimal number.</param>
internal sealed record FlutterwaveTransactionWire(
    [property: JsonPropertyName("id")] long? Id,
    [property: JsonPropertyName("tx_ref")] string? Reference,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("amount")] decimal? Amount)
{
    /// <summary>
    /// Converts the wire transaction into the plugin's own transaction, reading the status word into its enum here so
    /// only the parsed value travels on.
    /// </summary>
    /// <returns>The transaction.</returns>
    public FlutterwaveTransaction ToDomain()
    {
        return new FlutterwaveTransaction(
            Id, Reference, FlutterwaveStatusWords.ParseTransaction(Status), Currency, Amount);
    }
}
