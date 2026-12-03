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
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Flutterwave API | Notes |
|---|---|---|
| Start a payment | `POST /v3/payments` | The body carries the `tx_ref`, the amount, the currency, the return address, the customer (e-mail, and the payer's name and phone number when the host passes them), `configurations.session_duration` (the minutes the checkout page stays valid, see "Sessions"), the `payment_options`, title and logo the merchant set (see "Settings") and, when the invoice has one, a description of at most 100 characters. The payer is sent to `data.link`, which must be an `https` address on `flutterwave.com` or one of its subdomains, with no credentials and no port, or the payment is refused; the host gets the canonical form of that address. |
| Read the status | `GET /v3/transactions/verify_by_reference` | Asked for the `tx_ref` the plugin issued. A transaction that passes the checks in "Settlement" is `Paid`, with Flutterwave's transaction id, the amount in minor units and the currency for the host to compare with the invoice. Every other answer is pending while the session is open, and a reference with no transaction or a failed transaction is declined once the session is over, see "Sessions". An outage is raised so the host asks again. |
| Refund | `GET /v3/transactions/{id}/verify` (or `GET /v3/transactions/verify_by_reference` when the host recorded no id), `GET /v3/refunds`, then `POST /v3/transactions/{id}/refund` | A refund of the exact amount, with the host's refund id in `comments`. See "Refunds". |
| Receive a webhook | none (the host forwards `POST /api/plugins/flutterwave/callback/webhook`) | A verified `charge.completed` makes the plugin ask the host to read that order now. It settles nothing itself. See "Webhook". |

The gateway order id the host stores is the `tx_ref`: `hp-`, the host's order number, a hyphen and the UTC time the session
starts as fourteen digits (`hp-INV-1001-20261112031500`). The host hands the plugin nothing but this reference when it asks for
the status, so the start of the session travels in it: the plugin needs it to tell a session that is over from one that is
still open. The host makes an order number unique per attempt, so the reference is unique per attempt. Because the start is
part of it, a registration the host repeats after a failure gets a new reference and so a new payment link instead of meeting
Flutterwave's refusal of a reference it already holds; the earlier link, if it was created, closes by itself when its session
ends. An order number may hold only letters, digits, hyphens and underscores, at most 60 characters; any other is refused before
a call is made. The return address must be an absolute `https` address.

Amounts: Flutterwave writes an amount in the currency itself, with decimals (`10.50` for ten dollars and fifty cents, `1500` for
1500 shillings in a currency without decimals), and the host counts in minor units. The plugin converts exactly in both
directions with the decimals of the currency, which the SDK `PluginMoney` takes from ISO 4217. An amount Flutterwave reports that is not a whole number of minor units, is
not above zero or does not fit a 64 bit integer is never rounded and never wrapped: the payment stays pending.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `secret_key` | secret | yes | The secret key from Flutterwave, Settings, API keys. Stored encrypted by the host and never logged. A test key starts with `FLWSECK_TEST-` and is the only key accepted while the mode is `test`; a live key starts with `FLWSECK-` and is the only key accepted with `live`. Any other key is refused before any call, so a live key is never sent as a test key, a test key never as a live key and a key of unknown origin never anywhere. |
| `mode` | select: `test`, `live` | yes | Environment. An empty value means test; any other value, including `Live` or ` live`, is refused, so a typo cannot reach live money. Flutterwave serves both from `https://api.flutterwave.com`, so the mode only decides which key prefix is accepted. The option labels are translated into English, Russian and Armenian. |
| `currency` | select (15 currencies) | yes | The main currency the plugin charges in, written exactly as the select offers it (`USD`, not `usd`). It is the currency of a payment or refund for which the host states none. |
| `additional_currencies` | text | no | Further currencies the plugin charges in, a comma separated list of the codes the `currency` select offers, written the same way (`EUR,KES`), none repeated and none unknown, or the plugin stops with an error naming the setting. The host offers Flutterwave for an invoice in the main currency or in one of these (`AcceptsCurrency`), and your Flutterwave account must accept the currency. A payment or refund is made in the currency the host states (`PaymentInstruction.Currency`, `RefundInstruction.Currency`, SDK 3.19.0) with that currency's decimals. |
| `payment_options` | text | no | The payment methods the checkout page offers, a comma separated list of the names Flutterwave documents for `payment_options`, for example `card,mpesa,mobilemoneyghana,ussd,banktransfer,account`. Each name is lower case letters only, at most 32 characters, at most 20 names, none repeated; anything else is refused before any call. The plugin keeps no list of method names of its own, because Flutterwave adds them over time and refuses one it does not know. Empty leaves the choice to the Flutterwave dashboard. |
| `checkout_title` | text | no | The title at the top of the checkout page (`customizations.title`), cut to 100 characters. Empty leaves Flutterwave's own. |
| `checkout_logo` | text | no | The address of the logo on the checkout page (`customizations.logo`): one absolute `https` address with no credentials, at most 2048 characters, or the payment is refused before any call. Empty leaves Flutterwave's own. |
| `webhook_secret_hash` | secret | no | The secret hash that protects the webhook, see "Webhook". Stored encrypted by the host and never logged. Empty means every webhook is refused. |

**Why `mode` exists beside the key.** The mode does not select a host (Flutterwave serves test and live from one address, and the
key alone tells them apart). It is the merchant's stated intent, and the plugin checks the key's prefix against it before every call,
so a live key pasted while the mode says test, or the reverse, stops the plugin instead of silently moving real money or
failing at Flutterwave. Deriving the mode from the key would remove that guard, so both stay.

**The customer e-mail is the payer's own.** Flutterwave requires an e-mail address for every hosted payment. The host's payment
instruction carries the e-mail of the client the invoice belongs to (`PaymentInstruction.PayerEmail`, filled by the host from 0.8.0,
innovayse/hostpanel#1351), and the plugin sends that address as the customer. A payment with no address, or one that is not a plain
address (one address, no display name), is refused before any call: a shared fallback address would record every such payer at
Flutterwave as one customer. The address is personal data, so the plugin sends it only to Flutterwave and never writes it to a log
or an error message. The `customer_email` setting of earlier versions is gone, and a value stored under it is ignored.

**The order number.** The host's order number is also sent as `meta.order_number`, so a transaction in the Flutterwave dashboard
can be tied back to the host.

**The payer's name and phone number.** When the host passes `PaymentInstruction.PayerName` and `PayerPhone`, the plugin sends them
trimmed as `customer.name` and `customer.phonenumber`, which the Standard customer documents as optional; a blank value is left
out. The plugin checks neither length nor format and lets Flutterwave refuse a value it does not accept. Both are personal data and
are never logged. A host that does not pass them sends nothing extra.

**Inputs the plugin does not read.** `PaymentInstruction.Language` is not used because Flutterwave Standard takes no language and the
checkout page chooses it for the payer. `PaymentInstruction.CustomerRef` is not used because it belongs to saved payment methods,
which this plugin does not offer.

**One client per call.** The plugin builds its small API client on every call and does not cache it per credential: the client is
only the secret key beside the shared HTTP client, so building it costs nothing, and reading the settings each time means a key or
mode an administrator has just changed is used by the very next call.

## Settlement

Payments settle only through the host's status polling: the host calls `GetStatusAsync`, which verifies the transaction at
Flutterwave by the `tx_ref` every time. The plugin reads nothing from the payer's return address, and a webhook (see "Webhook")
only asks the host to poll one order sooner: neither the redirect nor a notification can settle a payment, because the plugin acts
on nothing in them.

A transaction is `Paid` only when all of these hold. A transaction that Flutterwave calls successful but that fails one of them stays
pending and a warning is logged; any other status is pending without a warning:

- Flutterwave calls its status `successful`, exactly that word in lower case;
- the answer names the requested `tx_ref`, exactly;
- the answer names the main currency or one of the additional currencies, exactly as the settings spell them (`usd` is not `USD`); a transaction in any other currency stays pending;
- the answer carries an id, which a refund is made by;
- the amount is a positive whole number of minor units.

The warning names the reference and never the key or the answer. A payment is never credited without a known positive amount in a
known currency. The status words are read from an explicit, case-sensitive table (`successful` and `failed` for a transaction, the
ten words of the refunds guide and `failed` for a refund); any other spelling is an unknown status. The `RawStatus` handed to the
host is the name of the status the word was read as (`Successful`, `Failed`, `Unknown`, or `NotFound` for a reference with no
transaction), never Flutterwave's own text.

## Sessions: how an unpaid payment ends

What the host does: it asks the plugin for the status of a session while the session is pending. It opens a new session for the
same invoice once its 20 minute window has passed, whatever the old session reported, and it never ends a session itself. A session
ends only when the plugin reports `Paid` or `Declined`; a session that stays `Pending` is never concluded, and the earlier link
stays payable unless Flutterwave closes it.

What the plugin does about it:

- It asks Flutterwave to close the checkout page after 15 minutes (`configurations.session_duration`, which Flutterwave documents
  as the minutes the session stays valid, 1440 at most; after it the page closes, the payer goes to the return address and
  uncompleted transactions are cancelled and marked failed). It adds 5 minutes of its own, so a payment made in the last moments
  is settled and verified before the session is read as lost. The session is therefore over 20 minutes after it started, the
  same as the host's window.
- The start of the session is the time in the reference (see above), taken from the injected clock.
- While the session is open, everything that is not a trusted success is `Pending`: a payer who fails an attempt can retry on the
  same page, and a hosted link nobody has tried yet has no transaction at all, so verifying its `tx_ref` finds none (HTTP 404 or
  400).
- Once the session is over, a reference Flutterwave knows no transaction for and a `failed` transaction are `Declined`. This is
  what the SDK means by `Declined`: declined, cancelled, refunded, or a session unknown to the gateway. Nothing is credited.
- A reference with no readable start (one this plugin did not issue), a status nobody knows and a success that fails a check are
  never declined; they say nothing about the payer giving up.
- A payment that succeeds stays `Paid` at any age.

## Refunds

The host calls `RefundAsync(RefundInstruction)`, or, because the plugin implements `IPaymentRefundStatePlugin` (SDK 3.19.0),
`StartRefundAsync`, which makes the same refund under the same retry rules and answers where it stands, and later
`GetRefundStateAsync(instruction, refundId)`, which reads that refund from the refund list of its transaction and changes nothing.
The reference is Flutterwave's refund id. Only a channel specific completed status (`completed-mpgs`, `completed-momo`,
`completed-bank-transfer`, `completed-offline`, `completed-preauth`) is completed. The plain `completed` word is described by
Flutterwave as a refund that was initiated, so it is pending with the pending words and `processing`; so is a word the plugin
does not know, because the host must not close a refund it cannot prove. `failed` is failed. A refund that is already `failed` when it is
created is refused, as with `RefundAsync`. The refund list is read rather than `GET /v3/refunds/{id}`, because Flutterwave's v3
reference is inconsistent about whether that call takes a refund id or a transaction id. The refund is made in the currency the
host states in `RefundInstruction.Currency`, or in the main currency when it states none.

Flutterwave has no idempotency key for a refund, so the plugin recognises a retry Flutterwave has no idempotency key for a refund, so the plugin recognises a retry
itself, and always before it sends anything:

1. It verifies the transaction. When the host recorded the transaction id of the payment (`RefundInstruction.TransactionId`, the id
   this plugin reported when the payment became paid), that exact transaction is verified by `GET /v3/transactions/{id}/verify`, and
   the answer must carry the same id. A recorded value that is not a positive whole number is refused before any call. When the
   host recorded none, the transaction is verified by its `tx_ref`, which answers the latest attempt of that reference. In both
   cases the answer must be for that reference, in the configured currency and carry an id. Only a 404 for the id means no
   transaction; any other refusal of the call is raised.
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

## Webhook

Polling decides every payment. A webhook only makes the host look sooner: after the sender is shown to be Flutterwave, the plugin
asks the host to read that one order (`IPluginHostPaymentApi.RequestOrderReadAsync`), and the host then calls `GetStatusAsync`,
which verifies at Flutterwave. The body's status and amount are never read, and nothing is marked paid from a webhook. A host that
does not offer the request still gets the answer 200, and the payment is settled by the host's polling as before.

To use it, type a secret hash of your choice into the `webhook_secret_hash` setting, then in the Flutterwave dashboard open
Settings, Webhooks, enter the same value as the Secret hash and set the URL to
`https://<your panel>/api/plugins/flutterwave/callback/webhook`. Flutterwave repeats the secret hash in the `verif-hash` header and
the plugin compares it with the setting in constant time. The answers are plain text:

- 403 when the setting is empty, the header is missing, repeated or different. With no secret hash set every webhook is refused.
- 400 when the body is over 64 KiB or is not a webhook with an event name and a `tx_ref`.
- 200 `ok` otherwise, whether or not the order was read. Only the `charge.completed` event for a reference this plugin issued
  asks the host to read an order; any other event or reference is acknowledged and ignored.

The plugin handles no refund event.

## Install

1. Download the signed ZIP from the plugin page on the plugin marketplace and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey` (the key id and public key are published with the download). A package
   signed with an unknown key is refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, the Flutterwave card, enter the secret key and the currency (and any additional currencies), choose test first and, if you want, the payment
   methods, the checkout title and the logo, then save and enable.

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
cover the request bodies, headers and queries, the exact amount conversion, the checkout address check, the status words and
the status mapping with its warnings and the session clock, refunds and their retry, the response limit, redirects, timeouts on a
fake clock, what failures reveal, configuration, the key and mode check, the layer rules, and that `plugin.json` reads as the SDK
manifest, names the entry point and declares exactly the settings the code reads.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Flutterwave/
  Domain/            currencies, exact amounts, references, session lifetime, status words, key check, checkout address check,
                     checkout settings checks (payment methods, logo), refund ledger, enums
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

The behaviour below follows Flutterwave's published v3 documentation and has been tested only against canned answers.
Confirm it with a test account before going live. Three points were read against the documentation on 2026-11-12 and it
does not settle them, so check these first, before the first release: the `tx_ref` length limit, the `comment` of a
listed refund and the `id` filter of `GET /v3/refunds`. Each is described below with what the documentation does say.

- Verifying by transaction id (`GET /v3/transactions/{id}/verify`) answers HTTP 404 for an id Flutterwave does not know. The plugin
  reads only a 404 as "no transaction" there, so any other answer, a 400 included, is raised as a refusal and the refund is not sent.
- A webhook carries the secret hash in the `verif-hash` header and a body with `event` and `data.tx_ref`, as the Flutterwave
  webhook documentation shows; check one test webhook against the dashboard before going live.
- Verifying by `tx_ref` a link nobody has tried yet answers HTTP 404 or HTTP 400, and once the payer has tried, `verify_by_reference` answers the transaction of the latest attempt. If Flutterwave answers such a
  reference differently, the call is raised as a refusal and the host asks again. Flutterwave sends no error code, only a
  sentence, so the plugin no longer reads the sentence: on verifying by `tx_ref` every 400 is read as "no transaction", which is
  safe only because the plugin builds the request itself, and a 400 that meant something else would look like a payment nobody
  started. Check with a test account which other cause could give a 400 there.
- `POST /v3/payments` honours `configurations.session_duration` as documented for Flutterwave Standard: the checkout page of that
  link no longer accepts a payment after the minutes given, and no payment can still arrive on it 20 minutes after the session
  started (the 15 minutes asked for and the plugin's 5 minutes of margin). If the page stayed payable, a payment made after the
  plugin declined the session would not be credited by this plugin.
- A payer whose attempt failed can retry on the same checkout page until the session ends. If a failed attempt closed the page, a
  `failed` transaction would be final earlier than the plugin treats it; the plugin only ever errs towards waiting.
- Once the session is over, verifying its `tx_ref` answers the `failed` transaction, or no transaction (404, or a 400 with the
  sentence above), and never a `successful` one for a payment the payer did not make.
- Flutterwave accepts the `tx_ref` the plugin builds, which is `hp-`, an order number of letters, digits, hyphens and
  underscores, a hyphen and the fourteen digit start, and refuses a reference it already holds. The longest reference is
  78 characters, a figure a test pins. The documentation (the Standard API reference and the Standard guide) calls the
  field a reference that must be unique and gives no length limit, no set of allowed characters and no error for a
  repeated reference, so the 60 characters of order number are the plugin's own conservative limit and not
  Flutterwave's. Check with a test account that a reference of 78 characters is accepted and that a second payment under
  the same reference is refused.
- The `amount` of a verified transaction is the amount the plugin asked for, as a JSON number (a number written as text is
  refused as unreadable), and `status` is the word `successful`, in lower case, for a payment. The member names are read exactly as
  documented, in lower case; a differently cased name is not read.
- `GET /v3/refunds` accepts `id=<transaction id>` to narrow the list to one transaction, names the transaction
  `transaction_id` and puts every refund on one page of 20 or fewer; the plugin refuses a list that says it has more
  pages. The documentation lists `id` among the query filters and describes it as the transaction id, the `data.id` of a
  verify answer. It shows `transaction_id` in every refund, a page size of 20 and no parameter to ask for another page.
  It shows the sentence `Error: Refund Id Not Found` with HTTP 400 as the answer to a list that holds nothing, and the
  plugin reads every 400 of the refund list as an empty list without reading the sentence. It does not settle the filter: the same description is written for
  the path id of `GET /v3/refunds/{id}`, whose example answer shows that id as a refund id, so the filter may match a
  refund id instead of a transaction id. A filter that did would make the list look empty for a transaction that has
  refunds, and the plugin could not recognise a retried refund. Check with a test account that a list filtered by the id
  of a refunded transaction returns the refunds of that transaction.
- The `comments` sent when creating a refund come back as `comment` in the refund list, unchanged. The documentation
  names the field `comments` in the refund request and in the refund notification, and `comment` in the refund list and
  in the answer for a single refund (an empty string in the first example and `null` in the second); it does not say
  anywhere that the list returns what the request sent. The documentation shows a notification that escapes some
  characters, which does not change the plugin's comment, because the host's refund id has none. Where the comment does
  not come back, a retry is recognised by the refunded total alone. Check with a test account that a refund created with
  the comment `Hostpanel refund <id>` is listed with exactly that `comment`.
- The refund endpoint accepts the amount as a decimal number, although its documentation types it as an integer, and answers with a
  refund that has an `id` and one of the statuses the refunds guide lists.
- The hosted link Flutterwave returns is an `https` address on `flutterwave.com` or a subdomain of it.
- `customizations.description` is accepted at 100 characters, a length the plugin chose because none is documented. The same holds
  for the 100 characters of `customizations.title` and the 2048 characters of `customizations.logo`.
- `payment_options` is honoured only when the "Disable preferred payment methods" preference of the Flutterwave dashboard is off, as
  the v3 Standard documentation says; the exact method names (`mobilemoneyghana`, `mpesa`, `ussd`, `banktransfer`, `account`) were not
  confirmed against a published list. Check each name you set with a test account.
- A transaction that has been refunded in full may no longer read as `successful`; the plugin therefore recognises a retry before it
  checks the status.
- The currencies in the `currency` and `additional_currencies` settings are all accepted for hosted checkout by your account and take amounts with the decimals
  ISO 4217 gives them.

## API version

The plugin uses the Flutterwave **v3** API. Flutterwave has published a v4 API (OAuth 2.0 access tokens that expire, a separate
sandbox, structured errors) and said, in its public beta announcement, that it has no immediate plans to deprecate v3 and that
moving is up to each developer; this was read from that announcement and third party guides, not from a notice on the v3
reference. The plugin stays on v3 until Flutterwave sets a v3 end date or v4 offers something v3 cannot do, since a move changes
authentication, endpoints, test data and the status words this plugin reads. Re-check the developer portal before building more
on v3.

## Not implemented

- Tokenised charges (`POST /v3/tokenized-charges`) and renewal without the payer. The host's saved method contract asks the plugin to
  list, default and remove a customer's stored methods live from the gateway, and Flutterwave has no call that lists the tokens of
  a payer, so the plugin would have to keep them in its own store. That, and the first card save flow, need a decision and a test
  account, so they are left out.
- The billing country, tax id, due date and invoice lines of `PaymentInstruction`: Flutterwave Standard
  `POST /v3/payments` has no field for them that the plugin could use, so they are not sent. The order number is sent as `meta`.
- A reversed payment (`GatewayPaymentState.Reversed`, SDK 3.19.0) from a chargeback. Flutterwave announces chargebacks by webhook
  only on request, the transaction keeps reading `successful`, and the payload was not confirmed against a test account, so the
  plugin reports no reversal. Refund webhook events are not relied on either.
- Saved methods (`IStoredCredentialPlugin`): the only token this plugin knows is a card token of a verified transaction, there is
  no call that lists the tokens of a payer, and the payment calls have no store of their own to keep them in. SDK 3.19.0 changed
  nothing for this, and it is revisited when payment calls get a store or Flutterwave documents a token list.
- A way to end a session at the
  host (the status call carries no session start, so the start travels in the reference) and shared helpers for status words,
  references and the refund ledger: all wait for the SDK work tracked in innovayse/hostpanel-sdk#95.
- Payment plans, subscriptions and virtual accounts: the host owns the renewal cycle.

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
- Responses from Flutterwave are never copied into errors: a failure carries the operation, the kind and the HTTP status only,
  and no inner exception, so a network error's text never reaches a message or a log. The body of a failure is never read:
  the kind of failure comes from the operation and the HTTP status. A rate limit (429) and a failure on Flutterwave's side (5xx)
  are told apart from a refusal.
- An answer is read only up to 1 MiB: one that announces more is refused before a byte is read, and one that does not announce its
  length is abandoned when it passes the limit.
- An answer is believed only when it came from `https://api.flutterwave.com` on the default port. The host's HTTP client follows
  redirects and the plugin cannot switch that off, so a redirect cannot be stopped, but its answer is never read; a 3xx answer is a
  failure too.
- Time (the session start, its age and the 30 second request timeout) comes from an injected clock.
- Flutterwave references are escaped before they are put in a query, and ids are numbers.
- The secret key must positively match the mode before any call is made.
- The payer is only ever sent to an `https` page of Flutterwave's own domain, and every API call goes only to
  `https://api.flutterwave.com`.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
