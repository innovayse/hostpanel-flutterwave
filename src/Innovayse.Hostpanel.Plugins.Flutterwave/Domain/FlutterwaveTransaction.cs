using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// A transaction as the plugin understands it, free of any wire format.
/// </summary>
/// <param name="Id">Flutterwave's own transaction id, which a refund is made against; null when it named none.</param>
/// <param name="Reference">The <c>tx_ref</c> the transaction carries; null when it named none.</param>
/// <param name="Status">The status Flutterwave's word reads as; unknown for a word this plugin does not know.</param>
/// <param name="CurrencyCode">
/// The alphabetic ISO 4217 currency code of the transaction, when Flutterwave stated it.
/// </param>
/// <param name="Amount">The amount of the transaction in the currency itself, when Flutterwave stated it.</param>
internal sealed record FlutterwaveTransaction(
    long? Id,
    string? Reference,
    FlutterwaveTransactionStatus Status,
    string? CurrencyCode,
    decimal? Amount);
