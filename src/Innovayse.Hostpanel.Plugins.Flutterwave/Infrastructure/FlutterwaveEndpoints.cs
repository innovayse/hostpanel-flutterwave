using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;

/// <summary>
/// The Flutterwave v3 endpoints this plugin calls, from the Standard, Transactions and Refunds documentation. Test and
/// live share one host: the secret key tells them apart.
/// </summary>
internal static class FlutterwaveEndpoints
{
    /// <summary>
    /// The host of the Flutterwave API, the only host a call is sent to and an answer is accepted from.
    /// </summary>
    public const string Host = "api.flutterwave.com";

    /// <summary>
    /// The address of the Flutterwave API.
    /// </summary>
    public const string BaseAddress = "https://" + Host;

    /// <summary>
    /// The collection of hosted payments: create a checkout link with a POST.
    /// </summary>
    public const string Payments = "/v3/payments";

    /// <summary>
    /// The path that verifies a transaction by the merchant's reference.
    /// </summary>
    public const string VerifyByReferencePath = "/v3/transactions/verify_by_reference";

    /// <summary>
    /// The collection of refunds: list them with a GET.
    /// </summary>
    public const string Refunds = "/v3/refunds";

    /// <summary>
    /// The collection of transactions: a refund is made below one of them.
    /// </summary>
    private const string Transactions = "/v3/transactions";

    /// <summary>
    /// The last segment of the path that refunds a transaction.
    /// </summary>
    private const string RefundSegment = "refund";

    /// <summary>
    /// The last segment of the path that verifies a transaction by its id.
    /// </summary>
    private const string VerifySegment = "verify";

    /// <summary>
    /// The query key that carries the merchant's reference.
    /// </summary>
    private const string ReferenceKey = "tx_ref";

    /// <summary>
    /// The query key that narrows a list of refunds to one transaction.
    /// </summary>
    private const string TransactionIdKey = "id";

    /// <summary>
    /// Gets the path and query that verify a transaction by its reference.
    /// </summary>
    /// <param name="reference">The <c>tx_ref</c>; escaped so it can never change the query.</param>
    /// <returns>The path with its query.</returns>
    public static string VerifyByReference(string reference)
    {
        return $"{VerifyByReferencePath}?{ReferenceKey}={Uri.EscapeDataString(reference)}";
    }

    /// <summary>
    /// Gets the path that verifies a transaction by the id Flutterwave gave it.
    /// </summary>
    /// <param name="transactionId">Flutterwave's id of the transaction.</param>
    /// <returns>The path.</returns>
    public static string VerifyById(long transactionId)
    {
        return $"{Transactions}/{transactionId.ToString(CultureInfo.InvariantCulture)}/{VerifySegment}";
    }

    /// <summary>
    /// Gets the path and query that list the refunds of a transaction.
    /// </summary>
    /// <param name="transactionId">Flutterwave's id of the transaction.</param>
    /// <returns>The path with its query.</returns>
    public static string RefundsOf(long transactionId)
    {
        return $"{Refunds}?{TransactionIdKey}={transactionId.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Gets the path that refunds a transaction.
    /// </summary>
    /// <param name="transactionId">Flutterwave's id of the transaction.</param>
    /// <returns>The path.</returns>
    public static string RefundOf(long transactionId)
    {
        return $"{Transactions}/{transactionId.ToString(CultureInfo.InvariantCulture)}/{RefundSegment}";
    }
}
