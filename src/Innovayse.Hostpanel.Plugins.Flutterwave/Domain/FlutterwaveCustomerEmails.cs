using System.Diagnostics.CodeAnalysis;
using System.Net.Mail;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Checks the e-mail address the plugin sends to Flutterwave as the customer of every payment. Flutterwave requires
/// one, and the host's payment instruction carries none, so the merchant sets it once.
/// </summary>
internal static class FlutterwaveCustomerEmails
{
    /// <summary>
    /// Tells whether a setting value is a plain e-mail address: one address, with no display name and no comment.
    /// </summary>
    /// <param name="value">The value, already trimmed; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the whole value is one address.</returns>
    public static bool IsValid([NotNullWhen(true)] string? value)
    {
        return !string.IsNullOrEmpty(value)
            && MailAddress.TryCreate(value, out var address)
            && string.Equals(address.Address, value, StringComparison.Ordinal);
    }
}
