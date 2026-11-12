using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;

/// <summary>
/// A call to Flutterwave failed: Flutterwave refused it, answered with something unreadable or from another address,
/// did not answer, or the refund it made did not happen. The message names the operation, the kind of failure and the
/// HTTP status, and nothing else: no response body, no credential and no payer data. It carries no inner exception
/// either, because the message of a network exception can name an address or part of a request, so a timeout and a
/// transport failure end here.
/// </summary>
internal sealed class FlutterwaveApiException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="operation">What was being done, for example <c>verify transaction</c>.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero when there was none.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    public FlutterwaveApiException(string operation, FlutterwaveFailureKind kind, int httpStatus = 0)
        : base(BuildMessage(operation, kind, httpStatus))
    {
        Kind = kind;
        HttpStatus = httpStatus;
    }

    /// <summary>
    /// Gets why the call failed.
    /// </summary>
    public FlutterwaveFailureKind Kind { get; }

    /// <summary>
    /// Gets the HTTP status, or zero when there was none.
    /// </summary>
    public int HttpStatus { get; }

    /// <summary>
    /// Builds the message from the parts that are safe to show.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    private static string BuildMessage(string operation, FlutterwaveFailureKind kind, int httpStatus)
    {
        var reason = kind switch
        {
            FlutterwaveFailureKind.Transport => "no usable response",
            FlutterwaveFailureKind.Refused or FlutterwaveFailureKind.NotFound or FlutterwaveFailureKind.NoRefunds or
                FlutterwaveFailureKind.RateLimited or FlutterwaveFailureKind.ServerError => $"HTTP {httpStatus}",
            FlutterwaveFailureKind.UnreadableAnswer => "unreadable answer",
            FlutterwaveFailureKind.IncompleteRefundList => "the refund list is incomplete",
            FlutterwaveFailureKind.RefundNotDone => "the refund was not made",
            FlutterwaveFailureKind.RedirectedAway => "the answer did not come from the Flutterwave API",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The failure kind is not defined."),
        };
        return $"Flutterwave {operation} failed: {reason}.";
    }
}
