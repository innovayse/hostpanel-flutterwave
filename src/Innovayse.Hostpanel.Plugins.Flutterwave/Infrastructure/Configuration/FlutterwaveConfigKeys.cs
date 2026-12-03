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
    /// The further alphabetic ISO 4217 currencies the plugin charges in besides <see cref="Currency"/>, comma
    /// separated; empty means <see cref="Currency"/> only.
    /// </summary>
    public const string AdditionalCurrencies = "additional_currencies";

    /// <summary>
    /// The payment methods the checkout page offers, as a comma separated list of Flutterwave <c>payment_options</c>
    /// names; empty leaves the choice to the Flutterwave dashboard.
    /// </summary>
    public const string PaymentOptions = "payment_options";

    /// <summary>
    /// The title shown at the top of the checkout page; empty leaves Flutterwave's own.
    /// </summary>
    public const string CheckoutTitle = "checkout_title";

    /// <summary>
    /// The secret hash the merchant set for webhooks in the Flutterwave dashboard; stored encrypted by the host. Empty
    /// means the plugin accepts no webhook.
    /// </summary>
    public const string WebhookSecretHash = "webhook_secret_hash";

    /// <summary>
    /// The https address of the logo shown on the checkout page; empty leaves Flutterwave's own.
    /// </summary>
    public const string CheckoutLogo = "checkout_logo";
}
