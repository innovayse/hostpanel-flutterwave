using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Checks the checkout address Flutterwave returns before the payer is sent to it: the payer only ever goes to a page
/// of Flutterwave's own, over <c>https</c>, with no credentials in the address.
/// </summary>
internal static class FlutterwaveCheckoutUrls
{
    /// <summary>
    /// The domain every Flutterwave checkout address sits on or below.
    /// </summary>
    public const string RootDomain = "flutterwave.com";

    /// <summary>
    /// Tells whether an address is an <c>https</c> page of Flutterwave's domain.
    /// </summary>
    /// <param name="url">The address to check; may be <see langword="null"/>, which is never a checkout.</param>
    /// <returns>
    /// <see langword="true"/> when the address is absolute, <c>https</c> on the default port, carries no credentials
    /// and names <see cref="RootDomain"/> or a subdomain of it.
    /// </returns>
    public static bool IsFlutterwave([NotNullWhen(true)] string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsDefaultPort
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        return string.Equals(uri.IdnHost, RootDomain, StringComparison.OrdinalIgnoreCase)
            || uri.IdnHost.EndsWith("." + RootDomain, StringComparison.OrdinalIgnoreCase);
    }
}
