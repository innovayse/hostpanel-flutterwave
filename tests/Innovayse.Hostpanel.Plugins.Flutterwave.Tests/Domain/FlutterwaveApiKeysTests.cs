using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The key prefix check: a key is accepted only for the environment its prefix names.
/// </summary>
public sealed class FlutterwaveApiKeysTests
{
    /// <summary>
    /// A test key suits the test mode and a live key suits the live mode.
    /// </summary>
    /// <param name="live"><see langword="true"/> for the live mode, <see langword="false"/> for the test mode.</param>
    /// <param name="key">The key.</param>
    [Theory]
    [InlineData(false, "FLWSECK_TEST-0123abcd-X")]
    [InlineData(true, "FLWSECK-0123abcd-X")]
    public void Suits_WithTheKeyOfTheEnvironment_ReturnsTrue(bool live, string key)
    {
        Assert.True(FlutterwaveApiKeys.Suits(ModeOf(live), key));
    }

    /// <summary>
    /// A key of the other environment, a key of unknown origin and a bare prefix are refused.
    /// </summary>
    /// <param name="live"><see langword="true"/> for the live mode, <see langword="false"/> for the test mode.</param>
    /// <param name="key">The key.</param>
    [Theory]
    [InlineData(false, "FLWSECK-0123abcd-X")]
    [InlineData(true, "FLWSECK_TEST-0123abcd-X")]
    [InlineData(false, "FLWPUBK_TEST-0123abcd-X")]
    [InlineData(true, "flwseck-0123abcd-X")]
    [InlineData(false, "FLWSECK_TEST-")]
    [InlineData(true, "FLWSECK-")]
    public void Suits_WithAnyOtherKey_ReturnsFalse(bool live, string key)
    {
        Assert.False(FlutterwaveApiKeys.Suits(ModeOf(live), key));
    }

    /// <summary>
    /// A mode nobody defined is refused rather than answered: it suits no key and is never taken for a known one.
    /// </summary>
    [Fact]
    public void Suits_WithAnUndefinedMode_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FlutterwaveApiKeys.Suits((FlutterwaveMode)0, "FLWSECK-0123abcd-X"));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FlutterwaveApiKeys.Suits((FlutterwaveMode)99, "FLWSECK_TEST-0123abcd-X"));
    }

    /// <summary>
    /// Names the mode a test row stands for.
    /// </summary>
    /// <param name="live"><see langword="true"/> for the live mode.</param>
    /// <returns>The mode.</returns>
    private static FlutterwaveMode ModeOf(bool live)
    {
        return live ? FlutterwaveMode.Live : FlutterwaveMode.Test;
    }
}
