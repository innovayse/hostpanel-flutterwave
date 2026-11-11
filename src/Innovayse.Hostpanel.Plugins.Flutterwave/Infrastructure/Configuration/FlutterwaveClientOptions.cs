using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;

/// <summary>
/// The environment and the secret key a <see cref="FlutterwaveApiClient"/> calls Flutterwave with.
/// </summary>
internal sealed class FlutterwaveClientOptions
{
    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="mode">Which Flutterwave environment the key belongs to.</param>
    /// <param name="secretKey">The secret key of that environment.</param>
    /// <exception cref="ArgumentException"><paramref name="secretKey"/> is empty.</exception>
    public FlutterwaveClientOptions(FlutterwaveMode mode, string secretKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);

        Mode = mode;
        SecretKey = secretKey;
    }

    /// <summary>
    /// Gets which Flutterwave environment the key belongs to.
    /// </summary>
    public FlutterwaveMode Mode { get; }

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
        return $"FlutterwaveClientOptions {{ Mode = {Mode}, SecretKey = *** }}";
    }
}
