using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The check of the checkout logo setting.
/// </summary>
public sealed class FlutterwaveLogoUrlsTests
{
    /// <summary>
    /// An empty or blank setting is valid and leaves the logo to Flutterwave.
    /// </summary>
    /// <param name="raw">The setting value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryNormalize_WithAnEmptySetting_IsValidAndHoldsNothing(string? raw)
    {
        var valid = FlutterwaveLogoUrls.TryNormalize(raw, out var normalized);

        Assert.True(valid);
        Assert.Null(normalized);
    }

    /// <summary>
    /// An https address is valid and comes back in its canonical form, trimmed.
    /// </summary>
    [Fact]
    public void TryNormalize_WithAnHttpsAddress_ReturnsTheCanonicalForm()
    {
        var valid = FlutterwaveLogoUrls.TryNormalize("  https://Panel.Example.com/a b.png  ", out var normalized);

        Assert.True(valid);
        Assert.Equal("https://panel.example.com/a%20b.png", normalized);
    }

    /// <summary>
    /// A plain http address, one with credentials, a relative one and another scheme are refused.
    /// </summary>
    /// <param name="raw">The setting value.</param>
    [Theory]
    [InlineData("http://panel.example.com/logo.png")]
    [InlineData("https://user:secret@panel.example.com/logo.png")]
    [InlineData("https://user@panel.example.com/logo.png")]
    [InlineData("/logo.png")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not an address")]
    public void TryNormalize_WithAnythingElse_IsRefused(string raw)
    {
        var valid = FlutterwaveLogoUrls.TryNormalize(raw, out var normalized);

        Assert.False(valid);
        Assert.Null(normalized);
    }

    /// <summary>
    /// An address longer than the limit is refused and one at the limit is accepted.
    /// </summary>
    [Fact]
    public void TryNormalize_AtAndOverTheLengthLimit_AcceptsTheLimitAndRefusesBeyond()
    {
        const string prefix = "https://panel.example.com/";
        var atLimit = prefix + new string('a', FlutterwaveLogoUrls.MaxLength - prefix.Length);
        var over = atLimit + "a";

        Assert.True(FlutterwaveLogoUrls.TryNormalize(atLimit, out _));
        Assert.False(FlutterwaveLogoUrls.TryNormalize(over, out _));
    }
}
