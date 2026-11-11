namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Builds the <c>tx_ref</c> of a payment, the merchant's own reference that Flutterwave requires to be unique and that
/// this plugin uses as the gateway order id. The host guarantees that an order number is unique per attempt, so a
/// reference derived from it only is unique per attempt too, and a retried registration of the same attempt meets
/// Flutterwave's own refusal of a reference it already holds instead of creating a second payment link.
/// </summary>
internal static class FlutterwaveReferences
{
    /// <summary>
    /// The prefix that marks a reference as this plugin's, so it cannot meet a reference of another system that shares
    /// the Flutterwave account.
    /// </summary>
    public const string Prefix = "hp-";

    /// <summary>
    /// The longest order number accepted; a conservative limit, because Flutterwave documents none.
    /// </summary>
    public const int MaxOrderNumberLength = 60;

    /// <summary>
    /// Builds the reference of a payment.
    /// </summary>
    /// <param name="orderNumber">The host's order number: letters, digits, hyphens and underscores only.</param>
    /// <returns>The reference.</returns>
    /// <exception cref="ArgumentException">
    /// The order number is empty, longer than <see cref="MaxOrderNumberLength"/> or holds another character.
    /// </exception>
    public static string ForPayment(string orderNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(orderNumber);
        if (orderNumber.Length > MaxOrderNumberLength || !orderNumber.All(IsAllowed))
        {
            throw new ArgumentException(
                "The order number must hold only letters, digits, hyphens and underscores, "
                + $"at most {MaxOrderNumberLength} characters.",
                nameof(orderNumber));
        }

        return Prefix + orderNumber;
    }

    /// <summary>
    /// Tells whether a character may appear in an order number.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for an ASCII letter or digit, a hyphen or an underscore.</returns>
    private static bool IsAllowed(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is '-' or '_';
    }
}
