namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Checks the <c>payment_options</c> setting, the list of payment methods the checkout page offers, for example
/// <c>card,mpesa,mobilemoneyghana</c>. Flutterwave adds method names over time, so the plugin does not keep its own
/// list of them: it only requires each name to be a plain lower case word, and Flutterwave refuses a name it does not
/// know.
/// </summary>
internal static class FlutterwavePaymentOptions
{
    /// <summary>
    /// The most methods one list may name; a conservative limit, because Flutterwave documents none.
    /// </summary>
    public const int MaxOptions = 20;

    /// <summary>
    /// The longest name of one method; a conservative limit, because Flutterwave documents none.
    /// </summary>
    public const int MaxNameLength = 32;

    /// <summary>
    /// The character that separates the names in the setting and in the request.
    /// </summary>
    public const char Separator = ',';

    /// <summary>
    /// Reads the setting into the value the request carries.
    /// </summary>
    /// <param name="raw">The setting as typed; may be <see langword="null"/>.</param>
    /// <param name="normalized">
    /// The names without the spaces around them, joined by commas, or <see langword="null"/> when the setting is empty.
    /// </param>
    /// <returns>
    /// <see langword="false"/> when a name is empty, is not lower case letters only, is too long, is repeated, or the
    /// list is too long; <see langword="true"/> otherwise, including for an empty setting.
    /// </returns>
    public static bool TryNormalize(string? raw, out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var names = raw.Split(Separator, StringSplitOptions.TrimEntries);
        if (names.Length > MaxOptions
            || !names.All(IsName)
            || names.Distinct(StringComparer.Ordinal).Count() != names.Length)
        {
            return false;
        }

        normalized = string.Join(Separator, names);
        return true;
    }

    /// <summary>
    /// Tells whether a text is one method name.
    /// </summary>
    /// <param name="name">The name, already trimmed.</param>
    /// <returns><see langword="true"/> for one to <see cref="MaxNameLength"/> lower case ASCII letters.</returns>
    private static bool IsName(string name)
    {
        return name.Length is > 0 and <= MaxNameLength && name.All(char.IsAsciiLetterLower);
    }
}
