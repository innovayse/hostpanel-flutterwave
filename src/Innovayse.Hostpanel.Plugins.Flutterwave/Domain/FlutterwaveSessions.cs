namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// How long a payment session lives. The plugin asks Flutterwave to close the checkout page after
/// <see cref="LifetimeMinutes"/> (the <c>session_duration</c> of the Standard payload, which Flutterwave documents as
/// the minutes a session stays valid, 1440 at most, after which uncompleted transactions are cancelled and marked
/// failed). A reference Flutterwave knows no transaction for, and a failed attempt the payer may still retry, mean
/// nothing against the payment while the session is open; once it is over they do.
/// </summary>
internal static class FlutterwaveSessions
{
    /// <summary>
    /// The minutes a hosted checkout page stays valid, sent as <c>session_duration</c>. It is short of the 20 minutes
    /// the host waits before it opens a new session for the same invoice, so the earlier page is closed by then.
    /// </summary>
    public const int LifetimeMinutes = 15;

    /// <summary>
    /// The minutes added after the lifetime before the session counts as over, so a payment made in its last moments
    /// is settled and verified before the session is read as lost. This plugin's own margin, not a Flutterwave figure.
    /// </summary>
    public const int SettleMinutes = 5;

    /// <summary>
    /// Tells whether a session is over: its lifetime and the settle margin have passed since it started.
    /// </summary>
    /// <param name="startedAt">When the session was started.</param>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> when no payment can still arrive on the session.</returns>
    public static bool IsOver(DateTimeOffset startedAt, DateTimeOffset now)
    {
        return now >= startedAt.AddMinutes(LifetimeMinutes + SettleMinutes);
    }
}
