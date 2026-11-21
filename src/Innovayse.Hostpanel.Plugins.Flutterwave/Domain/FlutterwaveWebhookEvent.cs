namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// What the plugin takes from a webhook: which event it is and the merchant reference it is about. Nothing else of the
/// body is read, because the plugin never acts on a notification: it only asks the host to read the order again.
/// </summary>
/// <param name="Name">The event name Flutterwave wrote, for example <c>charge.completed</c>.</param>
/// <param name="Reference">The <c>tx_ref</c> the event is about.</param>
internal sealed record FlutterwaveWebhookEvent(string Name, string Reference)
{
    /// <summary>
    /// The event Flutterwave sends when a charge ended, paid or not. It is the only event the plugin reacts to.
    /// </summary>
    public const string ChargeCompleted = "charge.completed";
}
