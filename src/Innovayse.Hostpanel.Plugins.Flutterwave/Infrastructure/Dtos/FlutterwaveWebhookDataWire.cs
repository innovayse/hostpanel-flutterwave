using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The <c>data</c> member of a webhook: only the reference is read, because the plugin takes no status or amount from a
/// notification.
/// </summary>
/// <param name="Reference">The merchant's <c>tx_ref</c>.</param>
internal sealed record FlutterwaveWebhookDataWire([property: JsonPropertyName("tx_ref")] string? Reference);
