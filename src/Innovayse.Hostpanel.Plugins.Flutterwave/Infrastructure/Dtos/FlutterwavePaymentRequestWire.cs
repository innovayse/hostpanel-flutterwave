using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

/// <summary>
/// The request that creates a hosted payment.
/// </summary>
/// <param name="Reference">The merchant's <c>tx_ref</c>.</param>
/// <param name="Amount">The amount in the currency itself, a decimal number.</param>
/// <param name="Currency">The alphabetic currency code.</param>
/// <param name="RedirectUrl">The address the payer is sent back to.</param>
/// <param name="Customer">The customer Flutterwave requires.</param>
/// <param name="Configurations">How long the checkout page lives.</param>
/// <param name="PaymentOptions">
/// The comma separated payment methods the checkout page offers; <see langword="null"/> leaves it out.
/// </param>
/// <param name="Customizations">The look of the checkout page; <see langword="null"/> leaves it out.</param>
/// <param name="Meta">The merchant data kept with the transaction.</param>
internal sealed record FlutterwavePaymentRequestWire(
    [property: JsonPropertyName("tx_ref")] string Reference,
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("redirect_url")] string RedirectUrl,
    [property: JsonPropertyName("customer")] FlutterwaveCustomerWire Customer,
    [property: JsonPropertyName("configurations")] FlutterwaveConfigurationsWire Configurations,
    [property: JsonPropertyName("payment_options"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? PaymentOptions,
    [property: JsonPropertyName("customizations"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FlutterwaveCustomizationsWire? Customizations,
    [property: JsonPropertyName("meta")] FlutterwavePaymentMetaWire Meta);
