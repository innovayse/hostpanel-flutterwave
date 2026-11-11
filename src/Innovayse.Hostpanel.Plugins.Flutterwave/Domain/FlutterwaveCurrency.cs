namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// One currency this plugin charges in.
/// </summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Flutterwave uses, for example <c>NGN</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>566</c>.</param>
/// <param name="Exponent">
/// How many decimal places the currency's minor unit stands for: 2 for cents, 0 for none.
/// </param>
internal sealed record FlutterwaveCurrency(string Alpha, string Numeric, int Exponent);
