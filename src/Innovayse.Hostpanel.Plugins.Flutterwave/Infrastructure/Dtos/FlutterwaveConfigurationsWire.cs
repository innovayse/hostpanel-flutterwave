using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The <c>configurations</c> member of the request that creates a hosted payment: how long the checkout page lives.
/// </summary>
/// <param name="SessionDuration">
/// The minutes the session stays valid for; Flutterwave closes the page after them and marks uncompleted transactions
/// failed. At most 1440.
/// </param>
internal sealed record FlutterwaveConfigurationsWire(
    [property: JsonPropertyName("session_duration")] int SessionDuration);
