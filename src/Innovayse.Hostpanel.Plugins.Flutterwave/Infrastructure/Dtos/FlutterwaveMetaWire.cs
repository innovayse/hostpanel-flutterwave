using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The <c>meta</c> member of a list answer.
/// </summary>
/// <param name="PageInfo">How the list is split into pages.</param>
internal sealed record FlutterwaveMetaWire(
    [property: JsonPropertyName("page_info")] FlutterwavePageInfoWire? PageInfo);
