using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The request that refunds part or all of a transaction.
/// </summary>
/// <param name="Amount">The amount to refund in the currency itself, a decimal number.</param>
/// <param name="Comments">The comment recorded on the refund, which carries the host's refund id.</param>
internal sealed record FlutterwaveRefundRequestWire(
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("comments")] string Comments);
