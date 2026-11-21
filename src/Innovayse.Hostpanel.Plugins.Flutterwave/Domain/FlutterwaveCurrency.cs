namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// One currency this plugin charges in. How many decimals its minor unit stands for is the SDK's
/// <c>PluginMoney.GetMinorUnitDigits</c> of the numeric code, so the plugin keeps no table of it.
/// </summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Flutterwave uses, for example <c>NGN</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>566</c>.</param>
internal sealed record FlutterwaveCurrency(string Alpha, string Numeric);
