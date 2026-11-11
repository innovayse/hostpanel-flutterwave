using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;

/// <summary>
/// Builds the JSON bodies this plugin sends to Flutterwave.
/// </summary>
internal static class FlutterwaveRequests
{
    /// <summary>
    /// The longest description sent to the checkout page; a conservative limit, because Flutterwave documents none and
    /// a text over it would otherwise risk a refused payment.
    /// </summary>
    public const int MaxDescriptionLength = 100;

    /// <summary>
    /// Builds the body that creates a hosted checkout link: the amount in the currency itself, the payer's return
    /// address and the customer Flutterwave requires.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="reference">The <c>tx_ref</c> of the payment.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="customerEmail">The e-mail address of the customer.</param>
    /// <returns>The JSON body.</returns>
    public static string CreatePayment(
        PaymentInstruction instruction,
        string reference,
        FlutterwaveCurrency currency,
        string customerEmail)
    {
        var body = new JsonObject
        {
            ["tx_ref"] = reference,
            ["amount"] = FlutterwaveAmounts.ToDecimal(instruction.AmountMinor, currency),
            ["currency"] = currency.Alpha,
            ["redirect_url"] = instruction.ReturnUrl,
            ["customer"] = new JsonObject { ["email"] = customerEmail },
        };

        if (!string.IsNullOrWhiteSpace(instruction.Description))
        {
            body["customizations"] = new JsonObject
            {
                ["description"] = Truncate(instruction.Description.Trim(), MaxDescriptionLength),
            };
        }

        return body.ToJsonString();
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
        var body = new JsonObject
        {
            ["amount"] = FlutterwaveAmounts.ToDecimal(amountMinor, currency),
            ["comments"] = comment,
        };
        return body.ToJsonString();
    }

    /// <summary>
    /// Cuts a text to a length limit.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="maxLength">The longest allowed length.</param>
    /// <returns>The text, shortened when needed.</returns>
    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
