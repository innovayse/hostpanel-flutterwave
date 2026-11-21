using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

/// <summary>
/// A host that offers the request to read an order, and keeps every order it was asked to read.
/// </summary>
internal sealed class FakeHostPaymentApi : FakeHostApi, IPluginHostPaymentApi
{
    /// <summary>
    /// Gets the gateway order ids the plugin asked the host to read, in order.
    /// </summary>
    public List<string> ReadRequests { get; } = new();

    /// <inheritdoc/>
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        ReadRequests.Add(gatewayOrderId);
        return Task.CompletedTask;
    }
}
