using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// When a payment session counts as over.
/// </summary>
public sealed class FlutterwaveSessionsTests
{
    /// <summary>
    /// The minutes the host waits before it opens a new session for the same invoice. The lifetime sent to Flutterwave
    /// and the settle margin together are exactly this long, as the README states.
    /// </summary>
    private const int HostWindowMinutes = 20;

    /// <summary>
    /// The lifetime sent to Flutterwave and the settle margin add up to exactly the host's session window, so a change
    /// of either value is noticed.
    /// </summary>
    [Fact]
    public void LifetimeMinutes_AddedToSettleMinutes_EqualsTheHostSessionWindow()
    {
        Assert.Equal(HostWindowMinutes, FlutterwaveSessions.LifetimeMinutes + FlutterwaveSessions.SettleMinutes);
    }

    /// <summary>
    /// The checkout page is asked to stay open for a positive time and to close before the host window ends, so the
    /// earlier page is closed by the time the host opens a new session.
    /// </summary>
    [Fact]
    public void LifetimeMinutes_WhenRead_ClosesThePageBeforeTheHostWindowEnds()
    {
        Assert.InRange(FlutterwaveSessions.LifetimeMinutes, 1, HostWindowMinutes - 1);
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
