namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// The currencies this plugin charges in. The host counts in minor units; Flutterwave counts in the currency itself
/// with decimals, which <see cref="FlutterwaveAmounts"/> works out from the SDK's ISO 4217 table.
/// </summary>
internal static class FlutterwaveCurrencies
{
    /// <summary>
    /// The currencies offered in the <c>currency</c> setting.
    /// </summary>
    internal static readonly IReadOnlyList<FlutterwaveCurrency> All =
    [
        new("EGP", "818"),
        new("EUR", "978"),
        new("GBP", "826"),
        new("GHS", "936"),
        new("KES", "404"),
        new("MWK", "454"),
        new("NGN", "566"),
        new("RWF", "646"),
        new("TZS", "834"),
        new("UGX", "800"),
        new("USD", "840"),
        new("XAF", "950"),
        new("XOF", "952"),
        new("ZAR", "710"),
        new("ZMW", "967"),
    ];

    /// <summary>
    /// Finds a currency by its alphabetic code.
    /// </summary>
    /// <param name="alpha">
    /// The code exactly as the setting offers it, in capital letters; may be <see langword="null"/>.
    /// </param>
    /// <returns>The currency, or <see langword="null"/> when this plugin does not charge in it.</returns>
    public static FlutterwaveCurrency? FromAlpha(string? alpha)
    {
        return All.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.Ordinal));
    }

    /// <summary>
    /// Finds a currency by its ISO 4217 numeric code, the form the host sends.
    /// </summary>
    /// <param name="numeric">The numeric code exactly as the host writes it; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when this plugin does not charge in it.</returns>
    public static FlutterwaveCurrency? FromNumeric(string? numeric)
    {
        return All.FirstOrDefault(c => string.Equals(c.Numeric, numeric, StringComparison.Ordinal));
    }

    /// <summary>
    /// Reads the <c>additional_currencies</c> setting: a comma separated list of alphabetic codes the plugin charges
    /// in, each exactly as the <c>currency</c> setting offers it. Spaces around a name are ignored and empty means none.
    /// Nothing is guessed: an unknown code or a repeated one makes the whole list unusable, so a typo never silently
    /// offers or hides a currency.
    /// </summary>
    /// <param name="raw">The setting value; may be <see langword="null"/>.</param>
    /// <param name="currencies">The currencies named, in the order given; empty for an empty setting.</param>
    /// <returns><see langword="true"/> when every name is a known currency and none repeats.</returns>
    public static bool TryParseList(string? raw, out IReadOnlyList<FlutterwaveCurrency> currencies)
    {
        var parsed = new List<FlutterwaveCurrency>();
        currencies = parsed;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        foreach (var name in raw.Split(','))
        {
            if (FromAlpha(name.Trim()) is not { } currency || parsed.Contains(currency))
            {
                return false;
            }

            parsed.Add(currency);
        }

        return true;
    }
}
