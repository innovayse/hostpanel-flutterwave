namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

/// <summary>
/// <para>
/// Which Flutterwave environment the plugin works against, the <c>mode</c> setting. Flutterwave serves both from the
/// same address and tells them apart by the secret key, so the mode only decides which key prefix is accepted.
/// </para>
/// <para>Values start at 1; 0 is not a mode.</para>
/// </summary>
internal enum FlutterwaveMode
{
    /// <summary>
    /// Flutterwave's test environment: a test secret key and no real money.
    /// </summary>
    Test = 1,

    /// <summary>
    /// Flutterwave's live environment: a live secret key and real money.
    /// </summary>
    Live = 2,
}
