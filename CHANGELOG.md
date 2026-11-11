# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-12

### Added

- First release: a Flutterwave Standard payment gateway built on `Hostpanel.Sdk` 3.5.0.
- Start a payment: a hosted checkout link for the invoice amount, created under a `tx_ref` built from the host's order number. The link must be an `https` page of flutterwave.com.
- Read the status by `tx_ref`: a `successful` transaction is paid only when the answer names the requested reference, the configured currency, an id and a positive amount that is a whole number of minor units; otherwise the status stays pending and a warning is logged. Every other answer is pending, and a reference with no transaction is pending, never declined.
- Exact amount conversion between the host's minor units and Flutterwave's decimals, with the decimals of each currency and no rounding.
- Refunds that recognise a retry before anything is sent: by the host's refund id in the refund comment, else by the refunded total, with a refused refund list that cannot be read exactly and a refusal of a refund above the paid amount.
- No webhook: payments settle through the host's status polling, which verifies the transaction at Flutterwave each time.
- A secret key is accepted only when its prefix matches the mode, `FLWSECK_TEST-` in test and `FLWSECK-` in live, before any call.
- Settings: secret key, mode (test or live), currency and customer e-mail, with English, Russian and Armenian labels.
- Marketplace listing: a cover and three screenshots in `screenshots/`, with their editable sources in `design/`.
- The plugin icon, the cover and the screenshots use Flutterwave's official logo files, with their shapes and colours unchanged.
