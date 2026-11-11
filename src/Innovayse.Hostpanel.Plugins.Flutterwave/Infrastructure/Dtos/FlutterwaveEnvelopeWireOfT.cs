using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The envelope every answer of Flutterwave is wrapped in.
/// </summary>
/// <typeparam name="T">The wire shape of the <c>data</c> member.</typeparam>
/// <param name="Status">The word <c>success</c> for a call that worked, <c>error</c> for one that did not.</param>
/// <param name="Data">The resource, or the list of resources.</param>
/// <param name="Meta">The pagination of a list answer.</param>
internal sealed record FlutterwaveEnvelopeWire<T>(
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("data")] T? Data,
    [property: JsonPropertyName("meta")] FlutterwaveMetaWire? Meta = null);
