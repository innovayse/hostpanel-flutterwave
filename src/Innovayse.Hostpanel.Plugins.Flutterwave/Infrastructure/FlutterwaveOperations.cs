namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;

/// <summary>
/// The names of the operations this plugin performs against Flutterwave, written once so a log line, an exception
/// message and a caller agree on them.
/// </summary>
internal static class FlutterwaveOperations
{
    /// <summary>
    /// Creating the hosted checkout link the payer pays on.
    /// </summary>
    public const string CreatePayment = "create payment";

    /// <summary>
    /// Verifying a transaction by the reference the plugin issued.
    /// </summary>
    public const string VerifyTransaction = "verify transaction";

    /// <summary>
    /// Verifying a transaction by the id Flutterwave gave it, which a refund uses when the host recorded that id.
    /// </summary>
    public const string VerifyTransactionById = "verify transaction by id";

    /// <summary>
    /// Listing the refunds of a transaction.
    /// </summary>
    public const string ListRefunds = "list refunds";

    /// <summary>
    /// Creating a refund.
    /// </summary>
    public const string CreateRefund = "create refund";
}
