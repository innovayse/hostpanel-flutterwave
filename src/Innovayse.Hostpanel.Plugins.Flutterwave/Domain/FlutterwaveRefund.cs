namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// A refund as the plugin understands it, free of any wire format.
/// </summary>
/// <param name="Id">
/// Flutterwave's refund id, the reference this plugin hands back to the host; null when it named none.
/// </param>
/// <param name="TransactionId">
/// The id of the transaction the refund belongs to; null when Flutterwave named none.
/// </param>
/// <param name="Status">The status word exactly as Flutterwave wrote it, for example <c>completed</c>.</param>
/// <param name="Amount">The refunded amount in the currency of the transaction, when Flutterwave stated it.</param>
/// <param name="Comment">
/// The comment recorded on the refund, which carries the host's refund id for a refund this plugin made.
/// </param>
internal sealed record FlutterwaveRefund(
    long? Id,
    long? TransactionId,
    string? Status,
    decimal? Amount,
    string? Comment);
