using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// When a payment session counts as over.
/// </summary>
public sealed class FlutterwaveSessionsTests
{
    /// <summary>
    /// The lifetime sent to Flutterwave is inside the 1440 minutes it allows and short of the 20 minutes the host waits
    /// before it opens a new session.
    /// </summary>
    [Fact]
    public void LifetimeMinutes_WhenRead_IsInsideTheDocumentedAndTheHostWindow()
    {
        Assert.InRange(FlutterwaveSessions.LifetimeMinutes, 1, 20);
        Assert.InRange(FlutterwaveSessions.LifetimeMinutes + FlutterwaveSessions.SettleMinutes, 1, 20);
    }

    /// <summary>
    /// A session is open until its lifetime and the settle margin have both passed, and over from that moment on.
    /// </summary>
    /// <param name="secondsSinceStart">How long ago the session started, in seconds.</param>
    /// <param name="expected">Whether the session is over.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(900, false)]
    [InlineData(1199, false)]
    [InlineData(1200, true)]
    [InlineData(1201, true)]
    [InlineData(86400, true)]
    public void IsOver_WithTheAgeOfTheSession_TellsOpenFromOver(int secondsSinceStart, bool expected)
    {
        var now = FlutterwaveSamples.StartedAt.AddSeconds(secondsSinceStart);

        Assert.Equal(expected, FlutterwaveSessions.IsOver(FlutterwaveSamples.StartedAt, now));
    }

    /// <summary>
    /// A clock that reads before the start of the session, as after a clock correction, leaves the session open.
    /// </summary>
    [Fact]
    public void IsOver_WhenTheClockReadsBeforeTheStart_IsFalse()
    {
        var before = FlutterwaveSamples.StartedAt.AddHours(-1);

        Assert.False(FlutterwaveSessions.IsOver(FlutterwaveSamples.StartedAt, before));
    }
}
