# Hostpanel Flutterwave plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an
invoice on Flutterwave's hosted checkout (Flutterwave Standard); the plugin reports the payment to the host and refunds it on
request. It uses the Flutterwave **v3** API. It is an external plugin: a separate .NET class library that references only the
published `Hostpanel.Sdk` package.

- Plugin id: `flutterwave`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.5.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Flutterwave API | Notes |
|---|---|---|
| Start a payment | `POST /v3/payments` | The body carries the `tx_ref`, the amount, the currency, the return address, the customer e-mail and, when the invoice has one, a description of at most 100 characters. The payer is sent to `data.link`, which must be an `https` address on `flutterwave.com` or one of its subdomains, with no credentials and no port, or the payment is refused. |
| Read the status | `GET /v3/transactions/verify_by_reference` | Asked for the `tx_ref` the plugin issued. A transaction that passes the checks in "Settlement" is `Paid`, with Flutterwave's transaction id, the amount in minor units and the currency for the host to compare with the invoice. Every other answer is pending. A reference Flutterwave knows no transaction for is pending too, see "Unknown references". An outage is raised so the host asks again. |
| Refund | `GET /v3/transactions/verify_by_reference`, `GET /v3/refunds`, then `POST /v3/transactions/{id}/refund` | A refund of the exact amount, with the host's refund id in `comments`. See "Refunds". |

The gateway order id the host stores is the `tx_ref`, which is `hp-` followed by the host's order number. The host makes an order
number unique per attempt, so the reference is unique per attempt, and a registration repeated for the same attempt meets
Flutterwave's own refusal of a reference it already holds instead of creating a second payment link. An order number may hold only
letters, digits, hyphens and underscores, at most 60 characters; any other is refused before a call is made. The return address
must be an absolute `https` address.

Amounts: Flutterwave writes an amount in the currency itself, with decimals (`10.5` for ten dollars and fifty cents, `1500` for
1500 shillings in a currency without decimals), and the host counts in minor units. The plugin converts exactly in both
directions with the decimals of the currency (ISO 4217). An amount Flutterwave reports that is not a whole number of minor units, is
not above zero or does not fit a 64 bit integer is never rounded and never wrapped: the payment stays pending.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `secret_key` | secret | yes | The secret key from Flutterwave, Settings, API keys. Stored encrypted by the host and never logged. A test key starts with `FLWSECK_TEST-` and is the only key accepted while the mode is `test`; a live key starts with `FLWSECK-` and is the only key accepted with `live`. Any other key is refused before any call, so a live key is never sent as a test key, a test key never as a live key and a key of unknown origin never anywhere. |
| `mode` | select: `test`, `live` | yes | Environment. An empty value means test; any other value is refused, so a typo cannot reach live money. Flutterwave serves both from `https://api.flutterwave.com`, so the mode only decides which key prefix is accepted. |
| `currency` | select (15 currencies) | yes | The one currency the plugin charges in. The host offers Flutterwave only for invoices in this currency. |
| `customer_email` | text | yes | The e-mail address sent to Flutterwave as the customer of every payment, see below. |

**The customer e-mail is one address for all payments.** Flutterwave requires an e-mail address for every hosted payment, and the
host's payment instruction carries none, so the merchant sets one address and the plugin sends it for every payer. The customer
e-mail Flutterwave receives is therefore that address, and the payer's own e-mail does not reach Flutterwave through this plugin.
The value must be a plain address: one address, with no display name.

## Settlement

Payments settle only through the host's status polling: the host calls `GetStatusAsync`, which verifies the transaction at
Flutterwave by the `tx_ref` every time. The plugin takes no webhook and reads nothing from the payer's return address: the
redirect and any notification could only repeat what the verification already reads from Flutterwave, and the plugin would act on
nothing in them.

A transaction is `Paid` only when all of these hold. A transaction that Flutterwave calls successful but that fails one of them stays
pending and a warning is logged; any other status is pending without a warning:

- Flutterwave calls its status `successful`;
- the answer names the requested `tx_ref`, exactly;
- the answer names the configured currency;
- the answer carries an id, which a refund is made by;
- the amount is a positive whole number of minor units.

The warning names the reference and never the key or the answer. A payment is never credited without a known positive amount in a
known currency.

## Unknown references and unfinished payments

The plugin never answers `Declined`; every answer that is not a trusted success is `Pending`. Two situations would otherwise
close a payment that can still be paid:

- A payer who fails a payment can retry on the same checkout page until the payment succeeds or the payer leaves, so a `failed`
  transaction is not final.
- A hosted link nobody has tried yet is understood to have no transaction, so verifying its `tx_ref` finds none. Declining it would
  let the host open a second session while the first can still be paid.

A reference Flutterwave knows no transaction for (an HTTP 404, or a 400 whose sentence begins `No transaction was found`) is
therefore pending. The host bounds how long a session may stay pending.

## Refunds

The host calls `RefundAsync(RefundInstruction)`. Flutterwave has no idempotency key for a refund, so the plugin recognises a retry
itself, and always before it sends anything:

1. It verifies the transaction by its `tx_ref`. The answer must be for that reference, in the configured currency and carry an id.
2. It lists the refunds of the transaction (`GET /v3/refunds?id=<transaction id>`). Refunds that name another transaction are
   ignored; one that names none makes the list unreadable.
3. A refund whose comment is `Hostpanel refund <RefundId>`, exactly, is the earlier try of this refund. The plugin answers it
   and sends nothing.
4. Failing that, the plugin sums the refunds that moved money back or have it on their way (every status except `failed`). When the
   sum already covers `AlreadyRefundedMinor` plus this refund, as the SDK describes for a gateway without an idempotency key, the
   refund happened: the newest refund is answered and nothing is sent. A refund made by hand in the Flutterwave dashboard counts in
   this sum because it moved money back too.
5. Only now must the transaction be `successful` with a known amount. A refund that would take the refunded total above the paid
   amount is refused. Otherwise the refund is created and Flutterwave's refund id is returned.

A refund list that cannot be read exactly sends nothing: a refund with no id, no transaction, no readable amount or a status this
plugin does not know raises an error, and so does a list over more than one page. An empty `RefundId` is refused before any call. The
overload without a refund id cannot tell a retry from a new refund and always creates one. A refund Flutterwave creates as `failed`
or in an unknown state is raised and never reported as done. Flutterwave's own minimums (for example 100 for NGN) surface as the
refusal Flutterwave answers with.

The plugin does not implement `IPaymentCancelPlugin`: an unpaid payment link needs no call.

## Install

1. Download the signed ZIP from the plugin page on the plugin marketplace and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey` (the key id and public key are published with the download). A package
   signed with an unknown key is refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, the Flutterwave card, enter the secret key, the currency and the customer e-mail, choose test first, save
   and enable.

## Testing against the test mode

Needs a Flutterwave account and a test secret key. Set `mode` to `test`, create an invoice in the configured currency, pay it with a
Flutterwave test card, return to the panel, and check that the invoice is paid and the Gateway Transaction Log shows the
transaction id. Then refund from the admin invoice and check the refund in the Flutterwave dashboard.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.Flutterwave.sln
dotnet build Innovayse.Hostpanel.Plugins.Flutterwave.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.Flutterwave.sln -c Release
```

The tests run against a fake HTTP handler that answers canned Flutterwave JSON, so they need no network and no credentials. They
cover the request bodies, headers and queries, the exact amount conversion, the checkout address check, the status mapping and its
warnings, refunds and their retry, configuration, the key and mode check, the layer rules, and that `plugin.json` reads as the SDK
manifest, names the entry point and declares exactly the settings the code reads.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Flutterwave/
  Domain/            currencies, exact amounts, references, key check, checkout address check, refund ledger, enums
  Application/       FlutterwavePaymentGateway (the entry point), status mapping, Interfaces/IFlutterwaveApi (the port)
  Infrastructure/    FlutterwaveApiClient, request bodies, endpoints, Dtos/ (Flutterwave JSON), Configuration/, Exceptions/
  plugin.json        the manifest shipped in the package
  assets/icon.svg    the plugin icon named by "icon" in plugin.json (plain SVG, no script or external reference)
screenshots/   the cover and three screenshots the marketplace shows (WebP, 1600 by 1000, at most 2 MiB each), shipped in the package
design/        the editable SVG source of each image (not packaged)
tests/Innovayse.Hostpanel.Plugins.Flutterwave.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                                 the house rules for this repository (start with rules/README.md)
.github/workflows/                                     ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`. In short: XML documentation on every type and member including private ones and tests,
braces on every block, one type per file, closed value sets are enums, and a secret is never logged or put in an exception
message.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow.
The steps, the one-time setup and the marketplace upload are the same as for the other Innovayse payment plugins and are
described in `rules/plugin.md` and in the header of `.github/workflows/release.yml`.

1. Raise `<Version>` in the project file and `version` in `plugin.json` to the same number, and add a `CHANGELOG.md` section
   headed `## [X.Y.Z]` with at least 10 characters of notes.
2. Merge to `main` once `ci.yml` is green.
3. Push the tag `vX.Y.Z` on the merged commit. `release.yml` checks the versions, builds and tests, waits for a reviewer to
   approve the `release` environment, signs `Innovayse.Hostpanel.Plugins.Flutterwave.dll`, `plugin.json`, `CHANGELOG.md` and
   `assets/icon.svg` and the `screenshots/` images, publishes `hostpanel-flutterwave-X.Y.Z.zip` with its SHA-256 as a GitHub
   release and uploads the same zip to the plugin marketplace. The plugin id `flutterwave` must already exist under the official
   publisher.

## Assumptions to verify in the test mode

The behaviour below follows Flutterwave's published v3 documentation and has been tested only against canned answers. Confirm it
with a test account before going live:

- Verifying by `tx_ref` a link nobody has tried yet answers HTTP 404 or a 400 whose sentence begins `No transaction was found`, and
  once the payer has tried, `verify_by_reference` answers the transaction of the latest attempt. If Flutterwave answers such a
  reference differently, the call is raised as a refusal and the host asks again.
- The `amount` of a verified transaction is the amount the plugin asked for, as a decimal number (or text of one), and `status` is
  the word `successful` for a payment.
- `GET /v3/refunds` accepts `id=<transaction id>` to narrow the list to one transaction, names the transaction `transaction_id` and
  puts every refund on one page of 20 or fewer; the plugin refuses a list that says it has more pages. The documentation shows the
  sentence `Error: Refund Id Not Found` with HTTP 400 as the answer to a list that holds nothing, and the plugin reads that exact
  sentence as an empty list.
- The `comments` sent when creating a refund come back as `comment` in the refund list, unchanged. The documentation shows a
  notification that escapes some characters, which does not change the plugin's comment, because the host's refund id has none.
  Where the comment does not come back, a retry is recognised by the refunded total alone.
- The refund endpoint accepts the amount as a decimal number, although its documentation types it as an integer, and answers with a
  refund that has an `id` and one of the statuses the refunds guide lists.
- The hosted link Flutterwave returns is an `https` address on `flutterwave.com` or a subdomain of it.
- Flutterwave accepts the `tx_ref` the plugin builds (`hp-`, then letters, digits, hyphens and underscores) and refuses a reference
  it already holds. The longest reference length it accepts is not documented, so the plugin keeps the order number to 60
  characters.
- `customizations.description` is accepted at 100 characters, a length the plugin chose because none is documented.
- A transaction that has been refunded in full may no longer read as `successful`; the plugin therefore recognises a retry before it
  checks the status.
- The currencies in the `currency` setting are all accepted for hosted checkout by your account and take amounts with the decimals
  ISO 4217 gives them.

## Brand assets

The Flutterwave name and logo belong to Flutterwave. The icon in `src/Innovayse.Hostpanel.Plugins.Flutterwave/assets/icon.svg`, and
the logo in the images under `design/` and `screenshots/`, are Flutterwave's own logo files as published in its press kit, with
their shapes and colours unchanged, used only to identify the integration. Source: the Flutterwave press kit,
`https://flutterwave.com/us/press-kit`, files `https://flutterwave.com/brand/Logo%20pack/Icon_FullColor.svg` (the icon) and
`https://flutterwave.com/brand/Logo%20pack/Logo_FullColor.svg` (the logo with its name). The icon file differs from the download only
in that the XML declaration and the editor comment are removed and a `role` and a `title` are added. This plugin is made and
published by Innovayse.

## Security

- The secret key is a `Secret` setting, kept out of logs, exception messages and `ToString`.
- Responses from Flutterwave are never copied into errors: a failure carries the operation, the kind and the HTTP status only. The
  one sentence the plugin reads from a failure body is compared with two known ones and discarded.
- Flutterwave references are escaped before they are put in a query, and ids are numbers.
- The secret key must positively match the mode before any call is made.
- The payer is only ever sent to an `https` page of Flutterwave's own domain, and every API call goes only to
  `https://api.flutterwave.com`.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
