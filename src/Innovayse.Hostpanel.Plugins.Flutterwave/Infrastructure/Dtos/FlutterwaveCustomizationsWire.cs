using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The <c>customizations</c> member of the request that creates a hosted payment. A member that is
/// <see langword="null"/> is left out, so Flutterwave keeps its own.
/// </summary>
/// <param name="Title">The title of the checkout page.</param>
/// <param name="Logo">The https address of the logo shown on the checkout page.</param>
/// <param name="Description">The description shown on the checkout page.</param>
internal sealed record FlutterwaveCustomizationsWire(
    [property: JsonPropertyName("title"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Title,
    [property: JsonPropertyName("logo"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Logo,
    [property: JsonPropertyName("description"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Description);
