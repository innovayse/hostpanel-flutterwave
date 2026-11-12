namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

/// <summary>
/// Why a call to Flutterwave failed, so a caller can tell a refusal from a rate limit, an outage, an unknown
/// transaction, an unreadable answer, an answer from another address and a refund that did not happen. Values start at
/// 1 and are never renumbered.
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

    /// <summary>
    /// Flutterwave asked the plugin to slow down (HTTP 429); the call may be repeated later.
    /// </summary>
    RateLimited = 8,

    /// <summary>
    /// Flutterwave failed on its side (HTTP 5xx); the call may be repeated later.
    /// </summary>
    ServerError = 9,

    /// <summary>
    /// The answer is a redirect, or did not come from the Flutterwave API address that was called, so it is never read
    /// or believed.
    /// </summary>
    RedirectedAway = 10,
}
