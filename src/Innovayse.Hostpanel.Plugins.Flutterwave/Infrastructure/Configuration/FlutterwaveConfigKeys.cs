namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;

/// <summary>
/// The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.
/// </summary>
internal static class FlutterwaveConfigKeys
{
    /// <summary>
    /// The Flutterwave secret key; stored encrypted by the host.
    /// </summary>
    public const string SecretKey = "secret_key";

    /// <summary>
    /// The environment, <c>test</c> or <c>live</c>.
    /// </summary>
    public const string Mode = "mode";

    /// <summary>
    /// The alphabetic ISO 4217 currency the plugin charges in.
    /// </summary>
    public const string Currency = "currency";

    /// <summary>
    /// The e-mail address sent to Flutterwave as the customer of a payment whose payer address the host does not pass.
    /// </summary>
    public const string CustomerEmail = "customer_email";
}
