using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Builds the <c>tx_ref</c> of a payment, the merchant's own reference that Flutterwave requires to be unique and that
/// this plugin uses as the gateway order id. The reference is the plugin prefix, the host's order number (unique per
/// attempt) and the UTC time the session started, so the start of a session travels with its reference: the host hands
/// the plugin nothing but the reference when it asks for the status, and the plugin needs the start to tell a session
/// that is over from one that is still open.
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
    /// The format of the session start at the end of a reference: UTC year to second, fourteen digits.
    /// </summary>
    public const string StampFormat = "yyyyMMddHHmmss";

    /// <summary>
    /// The character between the order number and the session start.
    /// </summary>
    private const char StampSeparator = '-';

    /// <summary>
    /// Builds the reference of a payment.
    /// </summary>
    /// <param name="orderNumber">The host's order number: letters, digits, hyphens and underscores only.</param>
    /// <param name="startedAt">When the session starts; written in UTC to the second.</param>
    /// <returns>The reference.</returns>
    /// <exception cref="ArgumentException">
    /// The order number is empty, longer than <see cref="MaxOrderNumberLength"/> or holds another character.
    /// </exception>
    public static string ForPayment(string orderNumber, DateTimeOffset startedAt)
    {
        ArgumentException.ThrowIfNullOrEmpty(orderNumber);
        if (orderNumber.Length > MaxOrderNumberLength || !orderNumber.All(IsAllowed))
        {
            throw new ArgumentException(
                "The order number must hold only letters, digits, hyphens and underscores, "
                + $"at most {MaxOrderNumberLength} characters.",
                nameof(orderNumber));
        }

        var stamp = startedAt.UtcDateTime.ToString(StampFormat, CultureInfo.InvariantCulture);
        return Prefix + orderNumber + StampSeparator + stamp;
    }

    /// <summary>
    /// Reads the session start out of a reference this plugin issued.
    /// </summary>
    /// <param name="reference">The reference, as the host stored it.</param>
    /// <returns>
    /// The session start in UTC, or <see langword="null"/> when the reference is not one this plugin issued with a
    /// start.
    /// </returns>
    public static DateTimeOffset? StartedAt(string reference)
    {
        var separator = reference.LastIndexOf(StampSeparator);
        if (!reference.StartsWith(Prefix, StringComparison.Ordinal) || separator <= Prefix.Length)
        {
            return null;
        }

        var stamp = reference[(separator + 1)..];
        if (stamp.Length != StampFormat.Length
            || !DateTimeOffset.TryParseExact(
                stamp,
                StampFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var startedAt))
        {
            return null;
        }

        return startedAt;
    }

    /// <summary>
    /// Tells whether a reference is one this plugin could have issued: its prefix, an order number of the allowed
    /// characters and length, and a session start. A reference of any other shape came from somewhere else.
    /// </summary>
    /// <param name="reference">The reference to test.</param>
    /// <returns><see langword="true"/> when <see cref="ForPayment"/> could have built the reference.</returns>
    public static bool IsIssued(string reference)
    {
        // A readable session start proves the prefix and a separator after it, so the order number can be cut out.
        if (StartedAt(reference) is null)
        {
            return false;
        }

        var orderNumber = reference[Prefix.Length..reference.LastIndexOf(StampSeparator)];
        return orderNumber.Length is > 0 and <= MaxOrderNumberLength && orderNumber.All(IsAllowed);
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
