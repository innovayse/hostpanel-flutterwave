using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The checkout address check: the payer is only ever sent to an https page of Flutterwave's own domain.
/// </summary>
public sealed class FlutterwaveCheckoutUrlsTests
{
    /// <summary>
    /// An https page of Flutterwave's domain or one of its subdomains is accepted.
    /// </summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://checkout.flutterwave.com/v3/hosted/pay/flwlnk-01hynrt7cd1fpm6gtef6khn93g")]
    [InlineData("https://flutterwave.com/pay/abc")]
    [InlineData("https://CHECKOUT.Flutterwave.com/pay/abc")]
    public void IsFlutterwave_WithAFlutterwavePage_ReturnsTrue(string url)
    {
        Assert.True(FlutterwaveCheckoutUrls.IsFlutterwave(url));
    }

    /// <summary>
    /// A missing address, a relative one, a plain http one, one with credentials or a port, and a host that only looks
    /// like Flutterwave's are refused.
    /// </summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/v3/hosted/pay/abc")]
    [InlineData("http://checkout.flutterwave.com/v3/hosted/pay/abc")]
    [InlineData("https://user:secret@checkout.flutterwave.com/v3/hosted/pay/abc")]
    [InlineData("https://checkout.flutterwave.com:8443/v3/hosted/pay/abc")]
    [InlineData("https://flutterwave.com.evil.example/pay/abc")]
    [InlineData("https://evilflutterwave.com/pay/abc")]
    [InlineData("https://evil.example/flutterwave.com")]
    [InlineData("javascript:alert(1)")]
    public void IsFlutterwave_WithAnythingElse_ReturnsFalse(string? url)
    {
        Assert.False(FlutterwaveCheckoutUrls.IsFlutterwave(url));
    }
}
