using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The <c>customer</c> member of the request that creates a hosted payment.
/// </summary>
/// <param name="Email">The e-mail address Flutterwave requires for the customer.</param>
internal sealed record FlutterwaveCustomerWire([property: JsonPropertyName("email")] string Email);
