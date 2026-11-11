using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The pagination of a list answer.
/// </summary>
/// <param name="TotalPages">How many pages the whole list spreads over.</param>
internal sealed record FlutterwavePageInfoWire(
    [property: JsonPropertyName("total_pages")] int? TotalPages);
