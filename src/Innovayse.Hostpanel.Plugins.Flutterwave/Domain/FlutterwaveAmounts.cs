namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// The conversion between the host's integer minor units and Flutterwave's decimal amounts. Flutterwave writes an
/// amount in the currency itself (<c>10.5</c> for ten dollars and fifty cents, <c>1050</c> for 1050 francs), so the
/// conversion depends on the currency's decimals. It is exact in both directions: an amount that is not a whole number
/// of minor units, or does not fit, is refused rather than rounded. It lives here so no other place formats or parses
/// one.
/// </summary>
internal static class FlutterwaveAmounts
{
    /// <summary>
    /// The base of the decimal places of a currency.
    /// </summary>
    private const decimal Ten = 10m;

    /// <summary>
    /// Writes an amount in minor units as the decimal Flutterwave expects.
    /// </summary>
    /// <param name="amountMinor">The amount in the host's minor units; positive.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <returns>The amount in the currency itself, exactly.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is zero or negative.</exception>
    public static decimal ToDecimal(long amountMinor, FlutterwaveCurrency currency)
    {
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "An amount must be positive.");
        }

        return amountMinor / Factor(currency);
    }

    /// <summary>
    /// Reads Flutterwave's decimal amount back into minor units.
    /// </summary>
    /// <param name="amount">The amount as Flutterwave wrote it; may be <see langword="null"/>.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <returns>
    /// The amount in minor units, or <see langword="null"/> when it is missing, not above zero, not a whole number of
    /// minor units or too large for a <see cref="long"/>.
    /// </returns>
    public static long? ToMinor(decimal? amount, FlutterwaveCurrency currency)
    {
        if (amount is not { } value || value <= 0)
        {
            return null;
        }

        var factor = Factor(currency);

        // Checked before multiplying, so the product can never overflow.
        if (value > long.MaxValue / factor)
        {
            return null;
        }

        var minor = value * factor;
        return minor == decimal.Truncate(minor) ? (long)minor : null;
    }

    /// <summary>
    /// Gets how many minor units make one unit of a currency.
    /// </summary>
    /// <param name="currency">The currency.</param>
    /// <returns>1 for a currency with no decimals, 100 for two, and so on.</returns>
    private static decimal Factor(FlutterwaveCurrency currency)
    {
        var factor = 1m;
        for (var place = 0; place < currency.Exponent; place++)
        {
            factor *= Ten;
        }

        return factor;
    }
}
