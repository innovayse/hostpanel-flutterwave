namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Checks the address of the logo shown on the checkout page. Flutterwave fetches it and shows it to the payer, so it
/// must be an https address that carries no credentials.
/// </summary>
internal static class FlutterwaveLogoUrls
{
    /// <summary>
    /// The longest address accepted, in characters; a conservative limit, because Flutterwave documents none.
    /// </summary>
    public const int MaxLength = 2048;

    /// <summary>
    /// Reads the setting into the address the request carries.
    /// </summary>
    /// <param name="raw">The setting as typed; may be <see langword="null"/>.</param>
    /// <param name="normalized">
    /// The canonical form of the address, or <see langword="null"/> when the setting is empty.
    /// </param>
    /// <returns>
    /// <see langword="false"/> when the value is not one absolute https address without credentials, or is too long;
    /// <see langword="true"/> otherwise, including for an empty setting.
    /// </returns>
    public static bool TryNormalize(string? raw, out string? normalized)
    {
        normalized = null;
        var value = raw?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        if (value.Length > MaxLength
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0)
        {
            return false;
        }

        normalized = uri.AbsoluteUri;
        return true;
    }
}
