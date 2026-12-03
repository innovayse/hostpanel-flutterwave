# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-03

### Added

- More than one currency. The new setting `additional_currencies` (a comma separated list, for example `EUR,KES`) adds currencies to the main `currency`; the plugin answers `AcceptsCurrency` for exactly those, and a payment or refund the host states in one of them (`PaymentInstruction.Currency`, `RefundInstruction.Currency`, SDK 3.19.0) is made in that currency with its own decimals. A currency outside the list is refused before any call, and a status call reads the currency from the transaction and credits it only when it is one of those. With no additional currency nothing changes. English, Russian and Armenian texts.
- Refund state. The gateway implements `IPaymentRefundStatePlugin`: `StartRefundAsync` makes the refund with the same retry rules as `RefundAsync` and reports where it stands, and `GetRefundStateAsync` reads that refund from the refund list of its transaction. Only a channel specific completed status (`completed-mpgs`, `completed-momo`, `completed-bank-transfer`, `completed-offline`, `completed-preauth`) is completed; the plain `completed` word (initiated, waiting for disbursement), the pending words, processing and a word nobody knows are pending, and `failed` is failed, so the host holds the amount as reserved until the money has gone.
- `meta.order_number` on a hosted payment: the host's order number, kept with the transaction and shown in the Flutterwave dashboard.

### Changed

- Built on `Hostpanel.Sdk` 3.19.0 (`sdkPackageVersion` 3.19.0). `minHostVersion` is now 0.12.0, the first host release that sends the payment currency and handles the refund state capability.
- A payment whose payer e-mail the host does not pass, or passes as something that is not a plain address, is refused before any call. Every such payer used to be recorded at Flutterwave as one customer under the fallback address.

### Removed

- The `customer_email` setting. The host passes the payer's own address from 0.8.0, so the fallback is never needed on 0.12.0. A value stored under that key is ignored.

### Not done

- Saved cards and tokenised charges, a reversal state from chargebacks, ending a session at the host and the session start without the reference, and shared helpers: each waits for the SDK or for Flutterwave, as the README says under "Not implemented".

## [1.3.0] - 2026-11-21

### Added

- Webhook. The plugin declares the `endpoints` capability and one callback route, `POST /webhook`, served by the host at `/api/plugins/flutterwave/callback/webhook`, and a new optional secret setting `webhook_secret_hash` with English, Russian and Armenian texts. A request is accepted only when the `verif-hash` header equals that setting, compared in constant time; with no secret hash set, or with a missing, repeated or different header, the answer is 403. A `charge.completed` event for a reference this plugin issued asks the host to read that order now (`RequestOrderReadAsync`); the body's status and amount are never read and nothing is marked paid, because the host's status call still verifies at Flutterwave. A body that is over 64 KiB or is not a webhook is answered 400, and every other request 200. A host that does not offer `RequestOrderReadAsync` (innovayse/hostpanel#1356) still gets 200 and settles by polling, as in 1.1.0.
- Refund by the transaction id the host recorded. When `RefundInstruction.TransactionId` is set, the transaction is verified by `GET /v3/transactions/{id}/verify` and the answer must carry that same id, so a refund no longer depends on the latest attempt of a reference. A value that is not a positive whole number is refused before any call. A host that passes none sends null and the plugin finds the transaction by its reference as in 1.1.0.
- The payer's name and phone number. `PaymentInstruction.PayerName` and `PayerPhone` are sent trimmed as `customer.name` and `customer.phonenumber`; a blank value is left out and neither is ever logged. A host that passes none sends nothing extra.
- Tests for the webhook, the refund by id, the payer details, the amount scale on the wire and the currencies against the SDK table.

### Changed

- The README says that the host fills the payer e-mail from 0.8.0 and that `customer_email` is only for a client with no address on file, and it lists what stays out of the plugin and why: saved methods, billing country, invoice lines, refund events, more than one currency and the session start.

## [1.2.0] - 2026-11-21

### Changed

- Built on `Hostpanel.Sdk` 3.11.0. `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0, because the plugin now calls `PluginMoney`, which an older host does not have.
- The conversion between the host's minor units and Flutterwave's decimal amounts now uses `PluginMoney` of the SDK, and the plugin no longer keeps the number of decimals of each currency in its own table. The amounts are the same value as before, but the JSON now carries the scale of the currency, so ten dollars and fifty cents is written `10.50` where it was `10.5`. A currency with no minor unit such as the Ugandan shilling is still written without a fraction, and an amount that is not a whole number of minor units or does not fit is still refused.

## [1.1.0] - 2026-11-20

### Added

- Setting `payment_options`: the payment methods the checkout page offers, a comma separated list of the names Flutterwave documents, sent as `payment_options`. Each name must be lower case letters, at most 32 characters, at most 20 names, none repeated; anything else is refused before any call. Empty leaves the choice to the Flutterwave dashboard.
- Settings `checkout_title` and `checkout_logo`: the title and the logo of the checkout page, sent as `customizations.title` and `customizations.logo`. The logo must be one absolute https address with no credentials.
- English, Russian and Armenian texts for the three new settings.
- README: why `mode` exists beside the key, why the API client is built per call, why `Language` and `CustomerRef` are not read, the API version note (the plugin stays on v3, Flutterwave has published v4 and announced no plan to retire v3), and the list of what is not implemented and why.

### Changed

- A failed call is classified by the operation and the HTTP status only. The body of a failure is no longer read, so no Flutterwave sentence is compared any more: a 404, or a 400 when verifying by `tx_ref`, means no transaction, and a 400 when listing refunds means no refunds. A 400 on any other call is a refusal.
- The `customer_email` fallback stays for now, because no released host fills `PaymentInstruction.PayerEmail` yet. It goes away once the host passes the payer e-mail (innovayse/hostpanel#1351). Since 1.3.0 the setting stays only for a client with no address on file.
- Tests for the request body, the checks of the new settings and the 400 handling.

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
