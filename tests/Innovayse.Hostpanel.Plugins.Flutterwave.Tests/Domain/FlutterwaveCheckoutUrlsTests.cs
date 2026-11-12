using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The checkout address check: the payer is only ever sent to an https page of Flutterwave's own domain, in the
/// canonical form that was checked.
/// </summary>
public sealed class FlutterwaveCheckoutUrlsTests
{
    /// <summary>
    /// An https page of Flutterwave's domain or one of its subdomains is accepted and written in its canonical form.
    /// </summary>
    /// <param name="url">The address.</param>
    /// <param name="canonical">The canonical form of the address.</param>
    [Theory]
    [InlineData(
        "https://checkout.flutterwave.com/v3/hosted/pay/flwlnk-01hynrt7cd1fpm6gtef6khn93g",
        "https://checkout.flutterwave.com/v3/hosted/pay/flwlnk-01hynrt7cd1fpm6gtef6khn93g")]
    [InlineData("https://flutterwave.com/pay/abc", "https://flutterwave.com/pay/abc")]
    [InlineData("https://CHECKOUT.Flutterwave.com/pay/abc", "https://checkout.flutterwave.com/pay/abc")]
    [InlineData("https://checkout.flutterwave.com/pay/a b", "https://checkout.flutterwave.com/pay/a%20b")]
    public void Canonical_WithAFlutterwavePage_ReturnsTheCanonicalAddress(string url, string canonical)
    {
        Assert.Equal(canonical, FlutterwaveCheckoutUrls.Canonical(url));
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
    public void Canonical_WithAnythingElse_ReturnsNull(string? url)
    {
        Assert.Null(FlutterwaveCheckoutUrls.Canonical(url));
    }
}
