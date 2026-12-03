using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The <c>meta</c> object of a hosted payment: merchant data Flutterwave keeps with the transaction and shows in its
/// dashboard, so a payment found there can be tied back to the host's order.
/// </summary>
/// <param name="OrderNumber">The host's order number of the payment.</param>
internal sealed record FlutterwavePaymentMetaWire([property: JsonPropertyName("order_number")] string OrderNumber);
