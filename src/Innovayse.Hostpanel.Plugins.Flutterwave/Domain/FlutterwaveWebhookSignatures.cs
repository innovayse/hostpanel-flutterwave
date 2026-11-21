using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// Decides whether a webhook comes from Flutterwave. The merchant types one secret hash into the Flutterwave dashboard
/// and into the plugin settings, and Flutterwave repeats it in the <c>verif-hash</c> header of every webhook it sends,
/// so the check is that the two are the same text.
/// </summary>
internal static class FlutterwaveWebhookSignatures
{
    /// <summary>
    /// The header that carries the secret hash.
    /// </summary>
    public const string HeaderName = "verif-hash";

    /// <summary>
    /// Compares the secret hash of the settings with the value of the header, in constant time, so the time the answer
    /// takes tells a sender nothing about how much of a guess was right.
    /// </summary>
    /// <param name="configuredHash">The secret hash of the settings, or <see langword="null"/> when none is set.</param>
    /// <param name="headerValue">The value of the <c>verif-hash</c> header, or <see langword="null"/> when absent.</param>
    /// <returns>
    /// <see langword="true"/> when both are present and equal; <see langword="false"/> when either is missing or empty,
    /// so an unconfigured plugin accepts nothing.
    /// </returns>
    public static bool Matches(string? configuredHash, string? headerValue)
    {
        if (string.IsNullOrEmpty(configuredHash) || string.IsNullOrEmpty(headerValue))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(configuredHash), Encoding.UTF8.GetBytes(headerValue));
    }
}
