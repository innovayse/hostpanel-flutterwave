# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.1] - 2026-11-12

### Changed

- Built on `Hostpanel.Sdk` 3.7.0. `minHostVersion` is unchanged, and a host that does not fill `PaymentInstruction.PayerEmail` still gets the setting as the fallback.
- The payer's own e-mail address from the host is sent to Flutterwave as the customer of a payment. The `customer_email` setting is no longer required and is used only as the fallback for a payer whose address the host does not pass; a payment with neither is refused before any call. The key is not renamed or removed, and an address is never logged.
- The HTTP steps go through the SDK `PluginHttp`: the bounded read of an answer, the check of where it came from, the 30 second deadline on the injected clock and the wrapping of a refused or dropped connection. The plugin's own copies of these steps are removed. A redirect answer is still refused as before, and the plugin keeps its own error type, to which every fault is mapped in one place.
- The tests use the SDK `PluginHttpContract` to check that the client does not follow a redirect.

- The session test pins the checkout lifetime plus the settle margin to exactly 20 minutes, the host's session window,
  so a change of either value is noticed. A test pins the longest reference to the 78 characters the README states.
- README: the `tx_ref` length limit, the `id` filter of `GET /v3/refunds` and the `comment` of a listed refund were read
  against the v3 documentation, which does not settle them. They stay listed as assumptions to check with a test account
  before the first release, with what the documentation does say about each.

## [1.0.0] - 2026-11-12

### Added

- First release: a Flutterwave Standard payment gateway built on `Hostpanel.Sdk` 3.5.0.
- Start a payment: a hosted checkout link for the invoice amount, created under a `tx_ref` built from the host's order number and the UTC start of the session. The link must be an `https` page of flutterwave.com and is handed to the host in its canonical form. The page is asked to close after 15 minutes (`configurations.session_duration`).
- Read the status by `tx_ref`: a `successful` transaction is paid only when the answer names the requested reference, the configured currency, an id and a positive amount that is a whole number of minor units; otherwise the status stays pending and a warning is logged. Every other answer is pending while the session is open; a reference with no transaction and a failed transaction are declined once the session is over (15 minutes asked of Flutterwave plus 5 minutes of margin, measured on an injected clock). The raw status handed to the host is the name of the parsed status, never Flutterwave's text.
- Status words, the currency and the answer's `status` word are matched exactly and case sensitively, from explicit tables; member names of Flutterwave's JSON are read exactly and numbers written as text are refused.
- Exact amount conversion between the host's minor units and Flutterwave's decimals, with the decimals of each currency and no rounding.
- Refunds that recognise a retry before anything is sent: by the host's refund id in the refund comment, else by the refunded total, with a refused refund list that cannot be read exactly and a refusal of a refund above the paid amount.
- No webhook: payments settle through the host's status polling, which verifies the transaction at Flutterwave each time.
- A secret key is accepted only when its prefix matches the mode, `FLWSECK_TEST-` in test and `FLWSECK-` in live, before any call.
- Settings: secret key, mode (test or live), currency and customer e-mail, with English, Russian and Armenian labels, the labels of the mode options included. The mode and the currency are matched exactly as the select offers them.
- `customer_email` is one address that Flutterwave gets as the customer of a payment. Release 1.0.1 sends the payer's own address from the host instead; the setting is never renamed or removed and stays as the fallback.
- Hardened calls: an answer is read only up to 1 MiB, an answer is believed only from `https://api.flutterwave.com` and a redirect is a failure, a rate limit (429) and a failure on Flutterwave's side (5xx) have kinds of their own, a failure carries no inner exception, and a refund list that does not state its page count is refused as incomplete.
- Marketplace listing: a cover and three screenshots in `screenshots/`, with their editable sources in `design/`.
- The plugin icon, the cover and the screenshots use Flutterwave's official logo files, with their shapes and colours unchanged.
