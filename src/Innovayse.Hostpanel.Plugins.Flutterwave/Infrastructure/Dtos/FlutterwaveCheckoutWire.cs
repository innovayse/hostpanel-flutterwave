using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The <c>data</c> member of the answer to creating a hosted payment.
/// </summary>
/// <param name="Link">The address of the hosted checkout page the payer is sent to.</param>
internal sealed record FlutterwaveCheckoutWire(
    [property: JsonPropertyName("link")] string? Link);
