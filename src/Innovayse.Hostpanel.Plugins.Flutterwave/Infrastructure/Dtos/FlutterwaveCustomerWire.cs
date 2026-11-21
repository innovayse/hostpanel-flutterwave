using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The <c>customer</c> member of the request that creates a hosted payment.
/// </summary>
/// <param name="Email">The e-mail address Flutterwave requires for the customer.</param>
/// <param name="Name">The payer's name, or <see langword="null"/> to leave it out.</param>
/// <param name="PhoneNumber">The payer's phone number, or <see langword="null"/> to leave it out.</param>
internal sealed record FlutterwaveCustomerWire(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name,
    [property: JsonPropertyName("phonenumber"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? PhoneNumber);
