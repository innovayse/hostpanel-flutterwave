using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Application.Interfaces;

/// <summary>
/// The calls this plugin makes to Flutterwave. The application layer depends on this port, never on the HTTP client
/// behind it.
/// </summary>
internal interface IFlutterwaveApi
{
    /// <summary>
    /// Creates the hosted checkout link of a payment.
    /// </summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="reference">The <c>tx_ref</c> of the payment, which becomes its gateway order id.</param>
    /// <param name="currency">The currency to charge in.</param>
    /// <param name="customerEmail">The e-mail address Flutterwave requires for the customer.</param>
    /// <param name="checkout">The payment methods, title and logo the merchant chose for the checkout page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The address of the checkout page, or <see langword="null"/> when Flutterwave named none.</returns>
    Task<string?> CreatePaymentAsync(
        PaymentInstruction instruction,
        string reference,
        FlutterwaveCurrency currency,
        string customerEmail,
        FlutterwaveCheckoutSettings checkout,
        CancellationToken ct);

    /// <summary>
    /// Verifies a transaction by its <c>tx_ref</c>.
    /// </summary>
    /// <param name="reference">The <c>tx_ref</c> of the payment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The transaction, or <see langword="null"/> when Flutterwave knows none under the reference. A payment link that
    /// the payer has not tried yet is in that state too, so it says nothing against the payment.
    /// </returns>
    Task<FlutterwaveTransaction?> FindTransactionAsync(string reference, CancellationToken ct);

    /// <summary>
    /// Verifies a transaction by the id Flutterwave gave it.
    /// </summary>
    /// <param name="transactionId">Flutterwave's id of the transaction.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction, or <see langword="null"/> when Flutterwave knows none under the id.</returns>
    Task<FlutterwaveTransaction?> FindTransactionByIdAsync(long transactionId, CancellationToken ct);

    /// <summary>
    /// Lists the refunds Flutterwave holds for a transaction.
    /// </summary>
    /// <param name="transactionId">Flutterwave's id of the transaction.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refunds; empty when the transaction was never refunded.</returns>
    Task<IReadOnlyList<FlutterwaveRefund>> ListRefundsAsync(long transactionId, CancellationToken ct);

    /// <summary>
    /// Refunds part or all of a transaction.
    /// </summary>
    /// <param name="transactionId">Flutterwave's id of the transaction.</param>
    /// <param name="currency">The currency of the transaction.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="comment">The comment to record on the refund, which carries the host refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund Flutterwave created: its id and its status, which is never failed or unknown.</returns>
    Task<FlutterwaveRefund> CreateRefundAsync(
        long transactionId,
        FlutterwaveCurrency currency,
        long amountMinor,
        string comment,
        CancellationToken ct);
}
