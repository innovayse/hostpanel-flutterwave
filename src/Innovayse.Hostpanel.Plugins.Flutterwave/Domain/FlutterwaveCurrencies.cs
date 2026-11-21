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
}
