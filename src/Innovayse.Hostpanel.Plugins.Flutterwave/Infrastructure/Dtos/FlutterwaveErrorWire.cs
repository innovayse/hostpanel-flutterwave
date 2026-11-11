using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The body Flutterwave answers a failed call with. The message is compared with the two known ones and never copied.
/// </summary>
/// <param name="Message">Flutterwave's sentence about the failure.</param>
internal sealed record FlutterwaveErrorWire(
    [property: JsonPropertyName("message")] string? Message);
