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
    /// Checks an address and writes it in its canonical form, which is what the payer is sent to and what was checked.
    /// </summary>
    /// <param name="url">The address to check; may be <see langword="null"/>, which is never a checkout.</param>
    /// <returns>
    /// The canonical absolute address when it is <c>https</c> on the default port, carries no credentials and names
    /// <see cref="RootDomain"/> or a subdomain of it; otherwise <see langword="null"/>.
    /// </returns>
    public static string? Canonical(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsDefaultPort
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        var onFlutterwave = string.Equals(uri.IdnHost, RootDomain, StringComparison.OrdinalIgnoreCase)
            || uri.IdnHost.EndsWith("." + RootDomain, StringComparison.OrdinalIgnoreCase);
        return onFlutterwave ? uri.AbsoluteUri : null;
    }
}
