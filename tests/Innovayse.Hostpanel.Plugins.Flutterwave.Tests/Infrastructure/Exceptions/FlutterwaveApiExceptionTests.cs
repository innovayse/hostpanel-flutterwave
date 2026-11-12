using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Infrastructure.Exceptions;

/// <summary>
/// What a failed call to Flutterwave says about itself: the operation, the kind and the HTTP status, and nothing else.
/// </summary>
public sealed class FlutterwaveApiExceptionTests
{
    /// <summary>
    /// Every kind has a message of its own, the failures that come with an HTTP status carry it, and the text of the
    /// exception is that message and nothing more.
    /// </summary>
    [Fact]
    public void Message_ForEveryKind_NamesTheOperationAndTheReason()
    {
        (FlutterwaveFailureKind Kind, int Status, string Reason)[] expected =
        [
            (FlutterwaveFailureKind.Transport, 0, "no usable response"),
            (FlutterwaveFailureKind.Refused, 401, "HTTP 401"),
            (FlutterwaveFailureKind.NotFound, 404, "HTTP 404"),
            (FlutterwaveFailureKind.NoRefunds, 400, "HTTP 400"),
            (FlutterwaveFailureKind.UnreadableAnswer, 200, "unreadable answer"),
            (FlutterwaveFailureKind.IncompleteRefundList, 200, "the refund list is incomplete"),
            (FlutterwaveFailureKind.RefundNotDone, 200, "the refund was not made"),
            (FlutterwaveFailureKind.RateLimited, 429, "HTTP 429"),
            (FlutterwaveFailureKind.ServerError, 503, "HTTP 503"),
            (FlutterwaveFailureKind.RedirectedAway, 302, "the answer did not come from the Flutterwave API"),
        ];

        Assert.Equal(Enum.GetValues<FlutterwaveFailureKind>().Length, expected.Length);
        foreach (var (kind, status, reason) in expected)
        {
            var ex = new FlutterwaveApiException("list refunds", kind, status);

            Assert.Equal($"Flutterwave list refunds failed: {reason}.", ex.Message);
            Assert.Equal(kind, ex.Kind);
            Assert.Equal(status, ex.HttpStatus);
            Assert.Null(ex.InnerException);
            Assert.Equal($"{typeof(FlutterwaveApiException).FullName}: {ex.Message}", ex.ToString());
        }
    }

    /// <summary>
    /// The values of the kinds are fixed: a kind is never renumbered.
    /// </summary>
    [Fact]
    public void Kind_Values_AreTheExplicitOnesThatWereReleased()
    {
        Assert.Equal(1, (int)FlutterwaveFailureKind.Transport);
        Assert.Equal(2, (int)FlutterwaveFailureKind.Refused);
        Assert.Equal(3, (int)FlutterwaveFailureKind.NotFound);
        Assert.Equal(4, (int)FlutterwaveFailureKind.NoRefunds);
        Assert.Equal(5, (int)FlutterwaveFailureKind.UnreadableAnswer);
        Assert.Equal(6, (int)FlutterwaveFailureKind.IncompleteRefundList);
        Assert.Equal(7, (int)FlutterwaveFailureKind.RefundNotDone);
        Assert.Equal(8, (int)FlutterwaveFailureKind.RateLimited);
        Assert.Equal(9, (int)FlutterwaveFailureKind.ServerError);
        Assert.Equal(10, (int)FlutterwaveFailureKind.RedirectedAway);
    }

    /// <summary>
    /// A kind nobody defined is refused rather than described as an unknown failure.
    /// </summary>
    [Fact]
    public void Constructor_WithAnUndefinedKind_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new FlutterwaveApiException("verify transaction", (FlutterwaveFailureKind)99));
    }
}
