using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Application.Interfaces;

/// <summary>
/// Reads the body of a Flutterwave webhook. The application layer depends on this port, never on the JSON shapes behind
/// it.
/// </summary>
internal interface IFlutterwaveWebhookReader
{
    /// <summary>
    /// Reads the event a webhook body carries.
    /// </summary>
    /// <param name="body">The raw body of the request.</param>
    /// <returns>
    /// The event name and reference, or <see langword="null"/> when the body is too large, is not JSON of the expected
    /// shape or names no event or reference.
    /// </returns>
    FlutterwaveWebhookEvent? Read(ReadOnlyMemory<byte> body);
}
