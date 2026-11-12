namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// The currencies this plugin charges in. The host counts in minor units; Flutterwave counts in the currency itself
/// with decimals, so each currency carries the number of decimals its minor unit stands for (ISO 4217).
/// </summary>
internal static class FlutterwaveCurrencies
{
    /// <summary>
    /// The currencies offered in the <c>currency</c> setting.
    /// </summary>
    private static readonly FlutterwaveCurrency[] Supported =
    [
        new("EGP", "818", 2),
        new("EUR", "978", 2),
        new("GBP", "826", 2),
        new("GHS", "936", 2),
        new("KES", "404", 2),
        new("MWK", "454", 2),
        new("NGN", "566", 2),
        new("RWF", "646", 0),
        new("TZS", "834", 2),
        new("UGX", "800", 0),
        new("USD", "840", 2),
        new("XAF", "950", 0),
        new("XOF", "952", 0),
        new("ZAR", "710", 2),
        new("ZMW", "967", 2),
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
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.Ordinal));
    }
}
