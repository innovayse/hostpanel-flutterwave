using System.Diagnostics.CodeAnalysis;
using System.Net.Mail;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Checks the e-mail address the plugin sends to Flutterwave as the customer of a payment. Flutterwave requires one:
/// it is the payer's address from the host's payment instruction, or the one the merchant sets for a payer whose
/// address the host does not pass.
/// </summary>
internal static class FlutterwaveCustomerEmails
{
    /// <summary>
    /// Tells whether a value is a plain e-mail address: one address, with no display name and no comment.
    /// </summary>
    /// <param name="value">The value, already trimmed when it is a setting; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the whole value is one address.</returns>
    public static bool IsValid([NotNullWhen(true)] string? value)
    {
        return !string.IsNullOrEmpty(value)
            && MailAddress.TryCreate(value, out var address)
            && string.Equals(address.Address, value, StringComparison.Ordinal);
    }
}
