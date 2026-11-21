using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Application;

/// <summary>
/// Turns what Flutterwave says about a transaction into the status the host understands. Every status handed to the
/// host is built here, and this is the one place that decides whether a successful answer can be trusted and whether a
/// payment that has not succeeded is lost.
/// </summary>
internal static class FlutterwaveTransactionStatusMapper
{
    /// <summary>
    /// The raw status reported for a reference Flutterwave knows no transaction for.
    /// </summary>
    public const string NotFoundRawStatus = "NotFound";

    /// <summary>
    /// Maps a transaction. A transaction is paid only when <see cref="Paid"/> accepts the answer. Anything else is
    /// pending while the session is open, because the payer may still pay or retry on the same checkout page: a payment
    /// link nobody has tried yet has no transaction, and a failed attempt can be retried. Once the session is over
    /// (<see cref="FlutterwaveSessions.IsOver"/>), a reference with no transaction and a failed transaction are
    /// declined. A successful answer that cannot be trusted and a status nobody knows are never declined: they say
    /// nothing about the payer giving up.
    /// </summary>
    /// <param name="transaction">
    /// The transaction as Flutterwave reports it, or <see langword="null"/> when it knows none.
    /// </param>
    /// <param name="requestedReference">The <c>tx_ref</c> the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to charge in.</param>
    /// <param name="now">The current time, which the session start in the reference is measured against.</param>
    /// <returns>The status for the host, and whether a successful answer was kept pending.</returns>
    public static FlutterwaveStatusReading Map(
        FlutterwaveTransaction? transaction,
        string requestedReference,
        FlutterwaveCurrency currency,
        DateTimeOffset now)
    {
        // A reference that carries no session start cannot be shown to be over, so it is never declined.
        var sessionOver = FlutterwaveReferences.StartedAt(requestedReference) is { } startedAt
            && FlutterwaveSessions.IsOver(startedAt, now);

        if (transaction is null)
        {
            return new FlutterwaveStatusReading(Closed(sessionOver, NotFoundRawStatus));
        }

        if (Paid(transaction, requestedReference, currency) is { } paid)
        {
            return new FlutterwaveStatusReading(
                new GatewayPaymentStatus(
                    GatewayPaymentState.Paid,
                    paid.TransactionId.ToString(CultureInfo.InvariantCulture),
                    transaction.Status.ToString(),
                    paid.AmountMinor,
                    currency.Numeric));
        }

        var rawStatus = transaction.Status.ToString();
        if (transaction.Status == FlutterwaveTransactionStatus.Failed)
        {
            return new FlutterwaveStatusReading(Closed(sessionOver, rawStatus));
        }

        var successful = transaction.Status == FlutterwaveTransactionStatus.Successful;
        return new FlutterwaveStatusReading(
            new GatewayPaymentStatus(GatewayPaymentState.Pending, null, rawStatus),
            PaidAnswerUnusable: successful);
    }

    /// <summary>
    /// Decides whether a transaction is the one asked for: it names the requested <c>tx_ref</c>, the configured
    /// currency and an id to refund it by, and, when the transaction was asked for by its id, that same id. This is the
    /// one place that decides it.
    /// </summary>
    /// <param name="transaction">The transaction as Flutterwave reports it.</param>
    /// <param name="requestedReference">The <c>tx_ref</c> the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to charge in.</param>
    /// <param name="requestedId">
    /// The id the transaction was asked for by, or <see langword="null"/> when it was asked for by its reference.
    /// </param>
    /// <returns>
    /// Flutterwave's id of the transaction, or <see langword="null"/> when the answer is not the one asked for.
    /// </returns>
    public static long? TransactionIdOf(
        FlutterwaveTransaction transaction,
        string requestedReference,
        FlutterwaveCurrency currency,
        long? requestedId = null)
    {
        var matches = string.Equals(transaction.Reference, requestedReference, StringComparison.Ordinal)
            && string.Equals(transaction.CurrencyCode, currency.Alpha, StringComparison.Ordinal)
            && (requestedId is null || transaction.Id == requestedId);
        return matches && transaction.Id is > 0 ? transaction.Id : null;
    }

    /// <summary>
    /// Decides whether a transaction is a payment that can be credited: it is successful, it is the one asked for and
    /// its amount is a known, positive whole number of minor units.
    /// </summary>
    /// <param name="transaction">The transaction as Flutterwave reports it.</param>
    /// <param name="requestedReference">The <c>tx_ref</c> the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to charge in.</param>
    /// <returns>
    /// The transaction id and the amount in minor units, or <see langword="null"/> when it cannot be trusted.
    /// </returns>
    public static (long TransactionId, long AmountMinor)? Paid(
        FlutterwaveTransaction transaction,
        string requestedReference,
        FlutterwaveCurrency currency)
    {
        if (transaction.Status == FlutterwaveTransactionStatus.Successful
            && TransactionIdOf(transaction, requestedReference, currency) is { } id
            && FlutterwaveAmounts.ToMinor(transaction.Amount, currency) is { } minor)
        {
            return (id, minor);
        }

        return null;
    }

    /// <summary>
    /// Builds the status of a payment that has not succeeded: declined once its session is over, pending before.
    /// </summary>
    /// <param name="sessionOver">Whether the session of the payment is over.</param>
    /// <param name="rawStatus">The raw status for diagnostics.</param>
    /// <returns>The status, which hands the host no transaction id and no amount.</returns>
    private static GatewayPaymentStatus Closed(bool sessionOver, string rawStatus)
    {
        var state = sessionOver ? GatewayPaymentState.Declined : GatewayPaymentState.Pending;
        return new GatewayPaymentStatus(state, null, rawStatus);
    }
}
