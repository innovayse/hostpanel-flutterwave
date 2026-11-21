using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Flutterwave.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Application;

/// <summary>
/// Answers a Flutterwave webhook. A webhook is only a hint that a payment may have changed: after the sender is shown to
/// be Flutterwave by the secret hash, the handler asks the host to read that one order again and settles nothing
/// itself, so the host's own call to <c>GetStatusAsync</c>, which verifies at Flutterwave, still decides every payment.
/// Nothing in the body but the event name and the reference is read, and the answer never says why a request was
/// refused beyond its status.
/// </summary>
internal sealed class FlutterwaveWebhookHandler
{
    /// <summary>
    /// The media type of every answer.
    /// </summary>
    private const string PlainText = "text/plain; charset=utf-8";

    /// <summary>
    /// The text of the answer to a webhook that was taken.
    /// </summary>
    private const string AcknowledgedText = "ok";

    /// <summary>
    /// The text of the answer to a webhook that was refused for its sender.
    /// </summary>
    private const string ForbiddenText = "forbidden";

    /// <summary>
    /// The text of the answer to a webhook whose body could not be read.
    /// </summary>
    private const string UnreadableText = "unreadable";

    /// <summary>
    /// Reads the body of a webhook.
    /// </summary>
    private readonly IFlutterwaveWebhookReader _reader;

    /// <summary>
    /// Structured logger; the secret hash and the body are never logged.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the handler.
    /// </summary>
    /// <param name="reader">Reads the body of a webhook.</param>
    /// <param name="logger">Structured logger.</param>
    public FlutterwaveWebhookHandler(IFlutterwaveWebhookReader reader, ILogger logger)
    {
        _reader = reader;
        _logger = logger;
    }

    /// <summary>
    /// Answers one webhook: 403 when no secret hash is configured or the header does not match it, 400 when the body
    /// cannot be read, and otherwise 200, after asking the host to read the order when the event is a completed charge
    /// for a reference this plugin issued and the host offers the request.
    /// </summary>
    /// <param name="call">The matched callback call.</param>
    /// <param name="configuredHash">The secret hash of the settings, or <see langword="null"/> when none is set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plain text answer.</returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, string? configuredHash, CancellationToken ct)
    {
        if (!FlutterwaveWebhookSignatures.Matches(configuredHash, HeaderValue(call)))
        {
            // Fail closed: with no secret hash set, no request can prove who sent it.
            _logger.LogWarning("Flutterwave webhook refused: the secret hash is not set or does not match");
            return Reply(HttpStatusCode.Forbidden, ForbiddenText);
        }

        var webhook = _reader.Read(call.Body);
        if (webhook is null)
        {
            return Reply(HttpStatusCode.BadRequest, UnreadableText);
        }

        // Only a finished charge of a reference this plugin issued can mean one of its payments changed. The body's own
        // status and amount are never read: the host asks Flutterwave through GetStatusAsync.
        if (webhook.Name == FlutterwaveWebhookEvent.ChargeCompleted
            && FlutterwaveReferences.IsIssued(webhook.Reference)
            && call.Host is IPluginHostPaymentApi host)
        {
            await host.RequestOrderReadAsync(webhook.Reference, ct);
        }

        return Reply(HttpStatusCode.OK, AcknowledgedText);
    }

    /// <summary>
    /// Finds the value of the secret hash header, whatever the case of its name. A header repeated with several values
    /// is ambiguous and counts as absent.
    /// </summary>
    /// <param name="call">The callback call.</param>
    /// <returns>The value, or <see langword="null"/> when the header is absent or repeated.</returns>
    private static string? HeaderValue(PluginCall call)
    {
        var values = call.Headers
            .Where(header => string.Equals(
                header.Key, FlutterwaveWebhookSignatures.HeaderName, StringComparison.OrdinalIgnoreCase))
            .Select(header => header.Value)
            .ToList();
        return values.Count == 1 && values[0].Count == 1 ? values[0][0] : null;
    }

    /// <summary>
    /// Builds a plain text answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The text of the answer.</param>
    /// <returns>The reply.</returns>
    private static PluginReply Reply(HttpStatusCode status, string text)
    {
        return PluginReply.Raw((int)status, Encoding.UTF8.GetBytes(text), PlainText);
    }
}
