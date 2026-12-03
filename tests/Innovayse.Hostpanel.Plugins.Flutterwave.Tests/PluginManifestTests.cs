using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Application;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests;

/// <summary>
/// The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// The SHA-256 of the official icon: its style rules and the class and path data of every shape, in file order,
    /// each line written as <c>style|rules</c> or <c>path|class|data</c> with runs of white space collapsed to one
    /// space.
    /// </summary>
    private const string OfficialIconDigest = "2b83971e2cbea3d40b6a8473cf2cee0e83a994a50e76ac9196d47e251f17282d";

    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Loads the manifest as written in the repository.
    /// </summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(PluginFiles.ReadManifestText(), Options)
            ?? throw new InvalidOperationException("plugin.json is empty.");
    }

    /// <summary>
    /// Collapses every run of white space to one space and trims the ends.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The collapsed text.</returns>
    private static string Collapse(string? text)
    {
        return Regex.Replace(text ?? string.Empty, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
    }

    /// <summary>
    /// The manifest declares version 2, a payment plugin, and the id the code reads its settings under.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_DeclaresAV2PaymentPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(FlutterwavePaymentGateway.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The plugin declares the endpoints capability and one callback route, the webhook, and the gateway implements the
    /// contract behind it. The route has no permission and does not stream; the plugin has no page of its own and no
    /// external origin.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_DeclaresTheEndpointsCapabilityAndTheWebhookRoute()
    {
        var manifest = Load();

        Assert.Equal(new[] { PluginCapabilities.Endpoints }, manifest.Capabilities.ToArray());
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(FlutterwavePaymentGateway)));
        var route = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, route.Method);
        Assert.Equal("/webhook", route.Path);
        Assert.Null(route.Permission);
        Assert.False(route.Streaming);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
        Assert.Empty(manifest.ExternalOrigins);
    }

    /// <summary>
    /// The gateway does not claim the cancel capability: an unpaid payment link needs no call.
    /// </summary>
    [Fact]
    public void Gateway_WhenInspected_IsNotAPaymentCancelPlugin()
    {
        Assert.False(typeof(IPaymentCancelPlugin).IsAssignableFrom(typeof(FlutterwavePaymentGateway)));
    }

    /// <summary>
    /// The plugin compiles against the SDK major the host requires.
    /// </summary>
    [Fact]
    public void Plugin_WhenInspected_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(FlutterwavePaymentGateway).Assembly
            .GetReferencedAssemblies()
            .Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }

    /// <summary>
    /// The entry point names the gateway class, and that class implements the payment contract.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_EntryPointIsThePaymentGateway()
    {
        var manifest = Load();

        var type = typeof(FlutterwavePaymentGateway).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(FlutterwavePaymentGateway), type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The manifest version equals the assembly version, so a release cannot ship a stale manifest.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(FlutterwavePaymentGateway).Assembly.GetName().Version;

        Assert.NotNull(assemblyVersion);
        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The settings are typed: the key is a secret, the mode is a select of test and live, and the key, the mode and
    /// the currency are required while the additional currencies and the three checkout settings are optional
    /// text, and the webhook secret hash is an optional secret.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_DeclaresTypedSettings()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);
        string[] optional =
        [
            FlutterwaveConfigKeys.AdditionalCurrencies,
            FlutterwaveConfigKeys.PaymentOptions,
            FlutterwaveConfigKeys.CheckoutTitle,
            FlutterwaveConfigKeys.CheckoutLogo,
        ];

        Assert.Equal(PluginSettingType.Secret, settings[FlutterwaveConfigKeys.SecretKey].Type);
        Assert.True(settings[FlutterwaveConfigKeys.SecretKey].Required);

        var mode = settings[FlutterwaveConfigKeys.Mode];
        Assert.Equal(PluginSettingType.Select, mode.Type);
        Assert.Equal(new[] { "test", "live" }, mode.Options.Select(o => o.Value).ToArray());
        Assert.Equal("test", mode.Default);

        Assert.Equal(PluginSettingType.Select, settings[FlutterwaveConfigKeys.Currency].Type);
        Assert.All(optional, key => Assert.Equal(PluginSettingType.Text, settings[key].Type));
        Assert.All(optional, key => Assert.False(settings[key].Required));

        var webhook = settings[FlutterwaveConfigKeys.WebhookSecretHash];
        Assert.Equal(PluginSettingType.Secret, webhook.Type);
        Assert.False(webhook.Required);
        Assert.All(
            settings.Values.Where(
                setting => !optional.Contains(setting.Key) && setting.Key != FlutterwaveConfigKeys.WebhookSecretHash),
            setting => Assert.True(setting.Required));
    }

    /// <summary>
    /// Every setting key the code reads is declared, and nothing is declared that the code ignores.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_DeclaresExactlyTheKeysTheCodeReads()
    {
        var declared = Load().GetSettings().Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var read = new[]
        {
            FlutterwaveConfigKeys.SecretKey,
            FlutterwaveConfigKeys.Mode,
            FlutterwaveConfigKeys.Currency,
            FlutterwaveConfigKeys.AdditionalCurrencies,
            FlutterwaveConfigKeys.PaymentOptions,
            FlutterwaveConfigKeys.CheckoutTitle,
            FlutterwaveConfigKeys.CheckoutLogo,
            FlutterwaveConfigKeys.WebhookSecretHash,
        }.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>
    /// The currency select offers exactly the currencies the code charges in: each one is known to the code, and the
    /// code knows no three letter currency the select leaves out.
    /// </summary>
    [Fact]
    public void Manifest_CurrencySelect_OffersExactlyTheCurrenciesTheCodeChargesIn()
    {
        var offered = Load().GetSettings()
            .Single(s => s.Key == FlutterwaveConfigKeys.Currency)
            .Options.Select(o => o.Value)
            .OrderBy(v => v, StringComparer.Ordinal)
            .ToList();
        var known = new List<string>();
        for (var first = 'A'; first <= 'Z'; first++)
        {
            for (var second = 'A'; second <= 'Z'; second++)
            {
                for (var third = 'A'; third <= 'Z'; third++)
                {
                    var alpha = new string([first, second, third]);
                    if (FlutterwaveCurrencies.FromAlpha(alpha) is not null)
                    {
                        known.Add(alpha);
                    }
                }
            }
        }

        Assert.NotEmpty(offered);
        Assert.Equal(known, offered);
    }

    /// <summary>
    /// The select defaults are real options.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_SelectDefaultsAreOptions()
    {
        foreach (var setting in Load().GetSettings().Where(s => s.Type == PluginSettingType.Select))
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>
    /// English, Russian and Armenian define the same keys, none of them empty.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_DefinesTheSameTextKeysInEveryLanguage()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            Assert.Equal(
                locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(
                texts.Values,
                text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of locale {name} is empty."));
        }
    }

    /// <summary>
    /// Every label and description of a setting is a text key that exists in the English locale.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_SettingTextsAreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>
    /// The labels of the mode options are text keys defined in every language, so the admin sees them in its own
    /// language rather than in English.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_ModeOptionLabelsAreTextKeysOfEveryLanguage()
    {
        var manifest = Load();
        var mode = manifest.GetSettings().Single(setting => setting.Key == FlutterwaveConfigKeys.Mode);

        foreach (var option in mode.Options)
        {
            foreach (var (name, texts) in manifest.Locales)
            {
                Assert.True(texts.ContainsKey(option.Label), $"Locale {name} has no text for {option.Label}.");
            }
        }
    }

    /// <summary>
    /// The icon is Flutterwave's official icon: the style rules and the class and path data of every shape hash to the
    /// value taken from the logo pack Flutterwave publishes (the source in the readme), so an edit or a redraw fails
    /// here.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_IconUsesTheOfficialIconShapes()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assets", "icon.svg");
        var lines = new List<string>();
        foreach (var element in XDocument.Load(path).Descendants())
        {
            if (element.Name.LocalName == "style")
            {
                lines.Add("style|" + Collapse(element.Value));
            }
            else if (element.Name.LocalName == "path")
            {
                var shape = (string?)element.Attribute("class") + "|" + Collapse((string?)element.Attribute("d"));
                lines.Add("path|" + shape);
            }
        }

        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines))));

        Assert.Equal(OfficialIconDigest, digest.ToLowerInvariant());
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships and
    /// is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_WhenRead_IconIsAPlainSvgInsideThePackage()
    {
        using var manifest = PluginFiles.ReadManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString() ?? string.Empty;

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString() ?? string.Empty);

        var path = Path.Combine(AppContext.BaseDirectory, icon);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = XDocument.Load(path).Root;
        Assert.NotNull(root);
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        var forbidden = new[]
        {
            "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set",
        };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(
                    attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase),
                    $"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName.Equals("href", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.StartsWith("#", attribute.Value);
                }

                if (attribute.Name.LocalName != "xmlns"
                    && attribute.Name.NamespaceName != "http://www.w3.org/2000/xmlns/")
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }
}
