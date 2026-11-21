using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Flutterwave.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;

/// <summary>
/// Reads the JSON body of a Flutterwave webhook into the event name and reference the plugin uses.
/// </summary>
internal sealed class FlutterwaveWebhookReader : IFlutterwaveWebhookReader
{
    /// <summary>
    /// The most bytes of a webhook body that are read; a webhook is a small document, and a larger one is refused rather
    /// than parsed.
    /// </summary>
    public const int MaxBodyBytes = 64 * 1024;

    /// <inheritdoc/>
    public FlutterwaveWebhookEvent? Read(ReadOnlyMemory<byte> body)
    {
        if (body.Length > MaxBodyBytes)
        {
            return null;
        }

        FlutterwaveWebhookWire? wire;
        try
        {
            wire = JsonSerializer.Deserialize<FlutterwaveWebhookWire>(body.Span);
        }
        catch (JsonException)
        {
            // A body that is not the expected shape names no event; the parser's message can quote it, so it is dropped.
            return null;
        }

        if (string.IsNullOrWhiteSpace(wire?.Event) || string.IsNullOrWhiteSpace(wire.Data?.Reference))
        {
            return null;
        }

        return new FlutterwaveWebhookEvent(wire.Event, wire.Data.Reference);
    }
}
