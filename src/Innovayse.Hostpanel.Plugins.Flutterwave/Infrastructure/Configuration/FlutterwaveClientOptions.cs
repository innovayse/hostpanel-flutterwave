namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;

/// <summary>
/// The secret key a <see cref="FlutterwaveApiClient"/> calls Flutterwave with. Flutterwave serves test and live from
/// one address and tells them apart by the key, so the key is all the client needs of the mode; the match between the
/// two is checked before the client is built.
/// </summary>
internal sealed class FlutterwaveClientOptions
{
    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="secretKey">The secret key of the configured environment.</param>
    /// <exception cref="ArgumentException"><paramref name="secretKey"/> is empty.</exception>
    public FlutterwaveClientOptions(string secretKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);

        SecretKey = secretKey;
    }

    /// <summary>
    /// Gets the secret key; never written to a log or an exception message.
    /// </summary>
    public string SecretKey { get; }

    /// <summary>
    /// Describes the options without the key, so a log line or a failed assertion cannot leak it.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return "FlutterwaveClientOptions { SecretKey = *** }";
    }
}
