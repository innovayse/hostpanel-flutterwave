using System.Globalization;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// The conversion between the host's integer minor units and Flutterwave's decimal amounts. Flutterwave writes an
/// amount in the currency itself (<c>10.50</c> for ten dollars and fifty cents, <c>1050</c> for 1050 francs), as a JSON
/// number the plugin reads as a <see cref="decimal"/>. The arithmetic and the minor unit digits of the currency are the
/// SDK's <see cref="PluginMoney"/>; what stays here is the step Flutterwave needs on top of it, a <see cref="decimal"/>
/// for the wire and a refusal that answers <see langword="null"/> instead of throwing for an amount Flutterwave
/// reported. It is exact in both directions: an amount that is not a whole number of minor units, or does not fit, is
/// refused rather than rounded. It lives here so no other place formats or parses one.
/// </summary>
internal static class FlutterwaveAmounts
{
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

        var text = PluginMoney.ToDecimalText(amountMinor, currency.Numeric);
        return decimal.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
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

        try
        {
            return PluginMoney.ToMinorUnits(value.ToString(CultureInfo.InvariantCulture), currency.Numeric);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            // A fraction below the minor unit, or an amount beyond a long: refused, never rounded or wrapped.
            return null;
        }
    }
}
