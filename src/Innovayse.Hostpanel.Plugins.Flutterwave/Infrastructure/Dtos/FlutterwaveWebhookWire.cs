using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// A webhook body as Flutterwave sends it: the event name and the data of the transaction it is about.
/// </summary>
/// <param name="Event">The event name, for example <c>charge.completed</c>.</param>
/// <param name="Data">The transaction the event is about.</param>
internal sealed record FlutterwaveWebhookWire(
    [property: JsonPropertyName("event")] string? Event,
    [property: JsonPropertyName("data")] FlutterwaveWebhookDataWire? Data);
