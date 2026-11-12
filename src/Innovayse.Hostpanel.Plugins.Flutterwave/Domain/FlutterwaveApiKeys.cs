using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Checks a secret key against the environment it is used in, so a live key is never sent as a test key, a test key
/// never as a live key, and a key of unknown origin never anywhere.
/// </summary>
internal static class FlutterwaveApiKeys
{
    /// <summary>
    /// The prefix of a test secret key.
    /// </summary>
    public const string TestPrefix = "FLWSECK_TEST-";

    /// <summary>
    /// The prefix of a live secret key.
    /// </summary>
    public const string LivePrefix = "FLWSECK-";

    /// <summary>
    /// Tells whether a key may be used in a mode. Only a test key suits the test mode and only a live key suits the
    /// live mode; a key with any other prefix, or one that is nothing but the prefix, is refused.
    /// </summary>
    /// <param name="mode">The configured mode.</param>
    /// <param name="secretKey">The secret key.</param>
    /// <returns><see langword="true"/> only when the key's prefix names the environment of the mode.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static bool Suits(FlutterwaveMode mode, string secretKey)
    {
        var prefix = mode switch
        {
            FlutterwaveMode.Test => TestPrefix,
            FlutterwaveMode.Live => LivePrefix,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "The mode is not a defined mode."),
        };
        return secretKey.Length > prefix.Length && secretKey.StartsWith(prefix, StringComparison.Ordinal);
    }
}
