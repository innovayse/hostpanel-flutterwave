namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

/// <summary>
/// Why a call to Flutterwave failed, so a caller can tell a refusal from an outage, an unknown transaction, an
/// unreadable answer and a refund that did not happen. Values start at 1.
/// </summary>
internal enum FlutterwaveFailureKind
{
    /// <summary>
    /// The call got no usable response: a timeout or a broken connection.
    /// </summary>
    Transport = 1,

    /// <summary>
    /// Flutterwave answered with a failure status.
    /// </summary>
    Refused = 2,

    /// <summary>
    /// Flutterwave answered that it knows no transaction under the reference asked for.
    /// </summary>
    NotFound = 3,

    /// <summary>
    /// Flutterwave answered that the transaction has no refunds.
    /// </summary>
    NoRefunds = 4,

    /// <summary>
    /// Flutterwave answered with success, but the answer is not the JSON the call promises.
    /// </summary>
    UnreadableAnswer = 5,

    /// <summary>
    /// The refund list spreads over more than one page, so it is incomplete and a retried refund cannot be told from a
    /// new one.
    /// </summary>
    IncompleteRefundList = 6,

    /// <summary>
    /// Flutterwave accepted the refund call, but the refund it created is failed or in a state this plugin does not
    /// know, so no money is known to go back.
    /// </summary>
    RefundNotDone = 7,
}
