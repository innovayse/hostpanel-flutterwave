namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// What the merchant chose for the checkout page of every payment: which payment methods it offers and how it looks.
/// Every member has already been checked, so the request builder only writes them out.
/// </summary>
/// <param name="PaymentOptions">
/// The <c>payment_options</c> value, a comma separated list of method names, or <see langword="null"/> to leave the
/// choice to the Flutterwave dashboard.
/// </param>
/// <param name="Title">The title of the checkout page, or <see langword="null"/> for Flutterwave's own.</param>
/// <param name="LogoUrl">The canonical https address of the logo, or <see langword="null"/> for Flutterwave's own.</param>
internal sealed record FlutterwaveCheckoutSettings(string? PaymentOptions, string? Title, string? LogoUrl);
