using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;

/// <summary>
/// Builds the JSON bodies this plugin sends to Flutterwave, from the typed request records in <c>Dtos</c>.
/// </summary>
internal static class FlutterwaveRequests
{
    /// <summary>
    /// The longest description sent to the checkout page; a conservative limit, because Flutterwave documents none and
    /// a text over it would otherwise risk a refused payment.
    /// </summary>
    public const int MaxDescriptionLength = 100;

    /// <summary>
    /// The longest title sent to the checkout page; a conservative limit, because Flutterwave documents none.
    /// </summary>
    public const int MaxTitleLength = 100;

    /// <summary>
    /// Builds the body that creates a hosted checkout link: the amount in the currency itself, the payer's return
    /// address, the customer Flutterwave requires (with the payer's name and phone number when the host passes them), how long the page lives, what the merchant chose for the page and the host's order number as <c>meta</c>.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="reference">The <c>tx_ref</c> of the payment.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="customerEmail">The e-mail address of the customer.</param>
    /// <param name="checkout">The payment methods, title and logo the merchant chose for the checkout page.</param>
    /// <returns>The JSON body.</returns>
    public static string CreatePayment(
        PaymentInstruction instruction,
        string reference,
        FlutterwaveCurrency currency,
        string customerEmail,
        FlutterwaveCheckoutSettings checkout)
    {
        var description = string.IsNullOrWhiteSpace(instruction.Description)
            ? null
            : Truncate(instruction.Description.Trim(), MaxDescriptionLength);
        var title = checkout.Title is null ? null : Truncate(checkout.Title, MaxTitleLength);
        var customizations = title is null && checkout.LogoUrl is null && description is null
            ? null
            : new FlutterwaveCustomizationsWire(title, checkout.LogoUrl, description);
        var body = new FlutterwavePaymentRequestWire(
            reference,
            FlutterwaveAmounts.ToDecimal(instruction.AmountMinor, currency),
            currency.Alpha,
            instruction.ReturnUrl,
            new FlutterwaveCustomerWire(
                customerEmail, TrimmedOrNull(instruction.PayerName), TrimmedOrNull(instruction.PayerPhone)),
            new FlutterwaveConfigurationsWire(FlutterwaveSessions.LifetimeMinutes),
            checkout.PaymentOptions,
            customizations,
            new FlutterwavePaymentMetaWire(instruction.OrderNumber));
        return JsonSerializer.Serialize(body);
    }

    /// <summary>
    /// Builds the body of a refund of part or all of a transaction.
    /// </summary>
    /// <param name="currency">The currency of the transaction.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="comment">The comment to record on the refund, which carries the host refund id.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(FlutterwaveCurrency currency, long amountMinor, string comment)
    {
        var body = new FlutterwaveRefundRequestWire(FlutterwaveAmounts.ToDecimal(amountMinor, currency), comment);
        return JsonSerializer.Serialize(body);
    }

    /// <summary>
    /// Trims a personal detail of the payer, so a blank one is left out of the request instead of sent empty. No length
    /// or format is checked: Flutterwave documents none, and it refuses a value it does not accept.
    /// </summary>
    /// <param name="value">The value, which may be <see langword="null"/>.</param>
    /// <returns>The trimmed value, or <see langword="null"/> when it is missing or blank.</returns>
    private static string? TrimmedOrNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <summary>
    /// Cuts a text to a length limit without splitting a surrogate pair, so the result is always valid text.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="maxLength">The longest allowed length, in UTF-16 code units; above zero.</param>
    /// <returns>The text, shortened when needed.</returns>
    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        var length = char.IsHighSurrogate(value[maxLength - 1]) ? maxLength - 1 : maxLength;
        return value[..length];
    }
}
