using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Domain;

/// <summary>
/// The check of the customer e-mail setting.
/// </summary>
public sealed class FlutterwaveCustomerEmailsTests
{
    /// <summary>
    /// A plain address is valid.
    /// </summary>
    /// <param name="value">The setting value.</param>
    [Theory]
    [InlineData("billing@example.com")]
    [InlineData("first.last+tag@mail.example.org")]
    public void IsValid_WithAPlainAddress_ReturnsTrue(string value)
    {
        Assert.True(FlutterwaveCustomerEmails.IsValid(value));
    }

    /// <summary>
    /// A missing value, text that is not an address, and an address with a display name or a second address are
    /// refused.
    /// </summary>
    /// <param name="value">The setting value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("billing")]
    [InlineData("billing@")]
    [InlineData("Billing <billing@example.com>")]
    [InlineData("a@example.com, b@example.com")]
    public void IsValid_WithAnythingElse_ReturnsFalse(string? value)
    {
        Assert.False(FlutterwaveCustomerEmails.IsValid(value));
    }
}
