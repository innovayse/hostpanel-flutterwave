using Innovayse.Hostpanel.Plugins.Flutterwave.Application;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

/// <summary>
/// A gateway wired to the fake Flutterwave with test-mode settings, ready for one test.
/// </summary>
internal sealed class GatewayHarness
{
    /// <summary>
    /// The secret key every harness is configured with; tests assert it never leaks.
    /// </summary>
    public const string SecretKey = "FLWSECK_TEST-secret-VALUE-X";

    /// <summary>
    /// The customer e-mail every harness is configured with.
    /// </summary>
    public const string CustomerEmail = "billing@example.com";

    /// <summary>
    /// Initializes the harness.
    /// </summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    public GatewayHarness(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(FlutterwaveConfigKeys.SecretKey)] = SecretKey,
            [Key(FlutterwaveConfigKeys.Mode)] = "test",
            [Key(FlutterwaveConfigKeys.Currency)] = "USD",
            [Key(FlutterwaveConfigKeys.CustomerEmail)] = CustomerEmail,
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Factory = new FakeHttpClientFactory(new HttpClient(Handler));
        Gateway = new FlutterwavePaymentGateway(configuration, Logger, Factory, Time);
    }

    /// <summary>
    /// Gets the fake Flutterwave the gateway talks to.
    /// </summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>
    /// Gets the factory the gateway asks for its HTTP client, which remembers the names it was asked for.
    /// </summary>
    public FakeHttpClientFactory Factory { get; }

    /// <summary>
    /// Gets the clock the gateway runs on. It starts at <see cref="FlutterwaveSamples.StartedAt"/>, the start of the
    /// sample session, and moves only when a test advances it, so no request ever times out by itself.
    /// </summary>
    public FakeTimeProvider Time { get; } = new(FlutterwaveSamples.StartedAt);

    /// <summary>
    /// Gets the logger the gateway writes to, which keeps every entry for assertions.
    /// </summary>
    public CapturingLogger<FlutterwavePaymentGateway> Logger { get; } = new();

    /// <summary>
    /// Gets the gateway under test.
    /// </summary>
    public FlutterwavePaymentGateway Gateway { get; }

    /// <summary>
    /// Builds the full configuration key of a setting, the way the SDK base class reads it.
    /// </summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{FlutterwavePaymentGateway.PluginId}:{name}";
    }
}
