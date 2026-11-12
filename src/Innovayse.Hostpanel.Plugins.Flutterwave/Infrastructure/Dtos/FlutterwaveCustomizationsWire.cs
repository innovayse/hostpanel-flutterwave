using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The <c>customizations</c> member of the request that creates a hosted payment.
/// </summary>
/// <param name="Description">The description shown on the checkout page.</param>
internal sealed record FlutterwaveCustomizationsWire([property: JsonPropertyName("description")] string Description);
