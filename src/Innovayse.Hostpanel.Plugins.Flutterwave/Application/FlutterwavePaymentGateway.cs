using System.Globalization;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Application;

/// <summary>
/// <para>
/// Flutterwave payment gateway plugin (Flutterwave Standard). A payment is a hosted checkout link for one invoice
/// amount, created with the merchant's own <c>tx_ref</c>; the payer is sent to the link and pays there. The plugin
/// verifies the transaction by that reference when the host asks for the status, and refunds through the transaction's
/// refund endpoint on request.
/// </para>
/// <para>
/// Payments settle only through that status call, which the host polls and which always reads Flutterwave's own state;
/// a verified webhook only asks the host to poll one order sooner (<see cref="IPluginEndpoints"/>), and nothing the
/// payer's return address carries is trusted. The payment link is asked to
/// close after <see cref="FlutterwaveSessions.LifetimeMinutes"/> minutes, and a payment that is still unpaid once that
/// session is over is declined. A refund that Flutterwave finishes later is reported as pending and read again through
/// <see cref="IPaymentRefundStatePlugin"/>. The plugin charges in the <c>currency</c> setting and in the currencies of
/// the <c>additional_currencies</c> setting, each invoice in its own currency. It does not implement <see cref="IPaymentCancelPlugin"/>: an unpaid payment link needs
/// no call. Configured from the admin Integrations page through the <c>integration:flutterwave:*</c> settings.
/// </para>
/// </summary>
public sealed class FlutterwavePaymentGateway : PaymentGatewayBase, IPaymentPlugin, IPaymentRefundStatePlugin, IPluginEndpoints
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "flutterwave";

    /// <summary>
    /// The currency used until an administrator picks another, so a fresh install charges nothing unexpected.
    /// </summary>
    private const string DefaultCurrency = "USD";

    /// <summary>
    /// The <c>mode</c> setting value that selects the test secret key.
    /// </summary>
    private const string TestModeName = "test";

    /// <summary>
    /// The <c>mode</c> setting value that selects the live secret key.
    /// </summary>
    private const string LiveModeName = "live";

    /// <summary>
    /// Structured logger, also passed through to the API client.
    /// </summary>
    private readonly ILogger<FlutterwavePaymentGateway> _logger;

    /// <summary>
    /// HTTP client used for every call to Flutterwave.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The clock the session start of a new payment is read from, the age of a session is measured on, and the request
    /// timeout of every call runs on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The shared HTTP steps, on the same clock as the request timeout of every call.
    /// </summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>
    /// Answers the Flutterwave webhook.
    /// </summary>
    private readonly FlutterwaveWebhookHandler _webhooks;

    /// <summary>
    /// Initializes the gateway; called by the plugin activator through its public constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public FlutterwavePaymentGateway(
        IConfiguration configuration,
        ILogger<FlutterwavePaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory, TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes the gateway with the clock it runs on. Internal on purpose, so the activator only ever sees the
    /// constructor that takes the system clock; tests drive the clock.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    /// <param name="time">The clock sessions are dated and timed on.</param>
    internal FlutterwavePaymentGateway(
        IConfiguration configuration,
        ILogger<FlutterwavePaymentGateway> logger,
        IHttpClientFactory httpClientFactory,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(time);

        _logger = logger;
        _http = httpClientFactory.CreateClient(PluginId);
        _time = time;
        _pluginHttp = new PluginHttp(time);
        _webhooks = new FlutterwaveWebhookHandler(new FlutterwaveWebhookReader(), logger);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">
    /// The currency setting names a currency this plugin does not charge in.
    /// </exception>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <remarks>
    /// The invoice currencies this plugin charges in are the <c>currency</c> setting and the
    /// <c>additional_currencies</c> setting. A currency outside them is not offered Flutterwave.
    /// </remarks>
    /// <exception cref="InvalidOperationException">A currency setting is wrong.</exception>
    public bool AcceptsCurrency(string currencyNumeric)
    {
        return AcceptedCurrencies().Any(c => string.Equals(c.Numeric, currencyNumeric, StringComparison.Ordinal));
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">
    /// The return address is not an absolute https address, or the order number cannot be used as a reference.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or wrong, the payment carries no usable payer e-mail, the payment currency is not one this
    /// plugin charges in, or the address Flutterwave returned for the payer is not a Flutterwave page.
    /// </exception>
    /// <exception cref="Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions.FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached.
    /// </exception>
    /// <remarks>
    /// <see cref="PaymentInstruction.Language"/> and <see cref="PaymentInstruction.CustomerRef"/> are deliberately not
    /// read: Flutterwave Standard takes no language, the checkout page picks it for the payer, and the customer
    /// reference belongs to saved payment methods, which this plugin does not offer.
    /// </remarks>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri)
            || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var reference = FlutterwaveReferences.ForPayment(instruction.OrderNumber, _time.GetUtcNow());
        var currency = CurrencyOf(instruction.Currency);
        var customerEmail = CustomerEmailOf(instruction);
        var checkout = ConfiguredCheckout();
        var link = await CreateClient().CreatePaymentAsync(
            instruction, reference, currency, customerEmail, checkout, ct);

        // The payer is sent to whatever address Flutterwave names; only a Flutterwave page may be handed to the host,
        // and in the canonical form that was checked.
        var checkoutUrl = FlutterwaveCheckoutUrls.Canonical(link)
            ?? throw new InvalidOperationException(
                "Flutterwave: the checkout address is not a Flutterwave page, so the payer is not sent to it.");
        return new PaymentSession(reference, checkoutUrl);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A payment is paid only when Flutterwave calls it successful and names the requested <c>tx_ref</c>, the
    /// configured currency and a positive amount that is a whole number of minor units; a successful answer that fails
    /// any of these stays pending and a warning is logged. Every other answer is pending while the session the
    /// reference carries is open, because the payer may still pay or retry on the same page. Once that session is over
    /// (<see cref="FlutterwaveSessions.IsOver"/>), a reference Flutterwave knows no transaction for and a failed
    /// transaction are declined, which is what the SDK means by a session unknown to the gateway. An outage is raised,
    /// so the host asks again.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions.FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached.
    /// </exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        var transaction = await CreateClient().FindTransactionAsync(gatewayOrderId, ct);

        // The status call carries no currency, so the transaction names it. It is trusted only when it is one this
        // plugin charges in; any other name falls back to the configured currency, which it then fails to match, so
        // the payment is kept pending and a warning is logged rather than credited.
        var currency = AcceptedCurrencies().FirstOrDefault(
                c => string.Equals(c.Alpha, transaction?.CurrencyCode, StringComparison.Ordinal))
            ?? ConfiguredCurrency();
        var reading = FlutterwaveTransactionStatusMapper.Map(transaction, gatewayOrderId, currency, _time.GetUtcNow());
        if (reading.PaidAnswerUnusable)
        {
            _logger.LogWarning(
                "Flutterwave reports transaction {Reference} as successful, but the answer does not match the "
                + "request or carries no usable amount, so it is kept pending",
                gatewayOrderId);
        }

        return reading.Status;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id, so it cannot tell a retry from a new refund and always makes one. The host
    /// calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or wrong, the transaction is unknown, is not the one asked for, holds no paid amount, would
    /// be refunded for more than it holds, or its refunds cannot be read exactly.
    /// </exception>
    /// <exception cref="Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions.FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached.
    /// </exception>
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return RefundIdOfAsync(gatewayOrderId, amountMinor, null, null, null, 0, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Flutterwave has no idempotency key for a refund. The host's <see cref="RefundInstruction.RefundId"/> is written
    /// into the refund's comment, and every call first reads the refunds Flutterwave holds for the transaction: a
    /// refund whose comment names the same id is the earlier try of this refund and is answered instead of making
    /// another; failing that, a refunded total that already covers <see cref="RefundInstruction.AlreadyRefundedMinor"/>
    /// plus this amount means the refund happened. A refund list that cannot be read exactly sends nothing.
    /// The transaction is verified by <see cref="RefundInstruction.TransactionId"/> when the host recorded it, and
    /// the answer must carry that same id; a host that records none leaves it <see langword="null"/>, and the
    /// transaction is then found by its reference, as before.
    /// </remarks>
    /// <exception cref="ArgumentException">The gateway order id or the refund id is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The amount is not above zero, or the amount already refunded is negative.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or wrong, the transaction is unknown, is not the one asked for, holds no paid amount, would
    /// be refunded for more than it holds, or its refunds cannot be read exactly.
    /// </exception>
    /// <exception cref="Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions.FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached.
    /// </exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // A blank id would protect nothing and match every refund that carries no id, so it is refused before any call.
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        return await RefundIdOfAsync(
            instruction.GatewayOrderId,
            instruction.AmountMinor,
            instruction.Currency,
            instruction.TransactionId,
            instruction.RefundId,
            instruction.AlreadyRefundedMinor,
            ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The same refund as <see cref="RefundAsync(RefundInstruction, CancellationToken)"/>, with the same retry rules,
    /// answered with where the refund stands: Flutterwave may only have initiated it, and it is then pending and the
    /// host asks again through <see cref="GetRefundStateAsync"/>. The reference is Flutterwave's refund id.
    /// </remarks>
    /// <exception cref="ArgumentException">The gateway order id or the refund id is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The amount is not above zero, or the amount already refunded is negative.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or wrong, the transaction is unknown, is not the one asked for, holds no paid amount, would
    /// be refunded for more than it holds, or its refunds cannot be read exactly.
    /// </exception>
    /// <exception cref="Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions.FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached.
    /// </exception>
    public async Task<PaymentRefundResult> StartRefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        var (id, status) = await RefundCoreAsync(
            instruction.GatewayOrderId,
            instruction.AmountMinor,
            instruction.Currency,
            instruction.TransactionId,
            instruction.RefundId,
            instruction.AlreadyRefundedMinor,
            ct);
        return ResultOf(id, status);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads the refunds Flutterwave holds for the transaction and answers the one whose id is the reference; nothing is
    /// changed. A reference that is not a positive whole number, or that names no refund of the transaction, is
    /// refused, so the host asks again instead of closing a refund nobody can prove.
    /// </remarks>
    /// <exception cref="ArgumentException">The gateway order id or the reference is empty.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or wrong, the reference is not a refund id of this plugin, the transaction is unknown or is
    /// not the one asked for, or Flutterwave lists no such refund for it.
    /// </exception>
    /// <exception cref="Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions.FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached.
    /// </exception>
    public async Task<PaymentRefundResult> GetRefundStateAsync(
        RefundInstruction instruction, string gatewayReference, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayReference);

        var refundId = PositiveIdOf(gatewayReference)
            ?? throw new InvalidOperationException("Flutterwave: the refund reference is not a refund id.");
        var currency = CurrencyOf(instruction.Currency);
        var client = CreateClient();
        var transactionId = await TransactionIdForRefundAsync(
            client, instruction.GatewayOrderId, instruction.TransactionId, currency, ct);
        var refund = (await client.ListRefundsAsync(transactionId, ct))
            .FirstOrDefault(listed => listed.Id == refundId && listed.TransactionId == transactionId)
            ?? throw new InvalidOperationException(
                "Flutterwave: the refund is not listed for the transaction, so its state is not known.");
        return ResultOf(gatewayReference, refund.Status);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The one route is the Flutterwave webhook. It is accepted only with the configured secret hash in the
    /// <c>verif-hash</c> header, and it never settles a payment: it asks the host to read the order, which verifies the
    /// transaction at Flutterwave. A host that cannot take the request still gets 200, and the payment is then settled
    /// by the host's own polling.
    /// </remarks>
    public Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        return _webhooks.HandleAsync(call, GetConfig(FlutterwaveConfigKeys.WebhookSecretHash)?.Trim(), ct);
    }

    /// <summary>
    /// Refunds a paid transaction and answers only the id of the refund, as the older refund calls of the host do.
    /// </summary>
    /// <param name="gatewayOrderId">The <c>tx_ref</c> of the payment.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="currencyNumeric">The numeric currency the host states, or <see langword="null"/>.</param>
    /// <param name="recordedTransactionId">The transaction id the host recorded, or <see langword="null"/>.</param>
    /// <param name="refundId">The host's stable refund id, or <see langword="null"/>.</param>
    /// <param name="alreadyRefundedMinor">What the host has recorded as refunded before this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Flutterwave refund id.</returns>
    /// <exception cref="InvalidOperationException">The refund cannot be made, see <see cref="RefundCoreAsync"/>.</exception>
    private async Task<string> RefundIdOfAsync(
        string gatewayOrderId,
        long amountMinor,
        string? currencyNumeric,
        string? recordedTransactionId,
        string? refundId,
        long alreadyRefundedMinor,
        CancellationToken ct)
    {
        return (await RefundCoreAsync(
            gatewayOrderId, amountMinor, currencyNumeric, recordedTransactionId, refundId, alreadyRefundedMinor, ct)).Id;
    }

    /// <summary>
    /// Refunds a paid transaction.
    /// </summary>
    /// <param name="gatewayOrderId">The <c>tx_ref</c> of the payment.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="currencyNumeric">
    /// The numeric currency the host says the payment was made in, or <see langword="null"/> for the configured one.
    /// </param>
    /// <param name="recordedTransactionId">
    /// The transaction id the host recorded for the payment, or <see langword="null"/> when it recorded none.
    /// </param>
    /// <param name="refundId">
    /// The host's stable refund id, which makes a retry recognise its own refund, or <see langword="null"/> for a call
    /// that cannot be retried safely.
    /// </param>
    /// <param name="alreadyRefundedMinor">What the host has recorded as refunded before this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The Flutterwave refund id and the status it has; the same refund on a retry of a refund that happened.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">
    /// The recorded transaction id is not a positive number, the transaction is unknown, is not the one asked for, holds no paid amount, would be refunded for more than it
    /// holds, or its refunds cannot be read exactly.
    /// </exception>
    /// <exception cref="Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions.FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached.
    /// </exception>
    private async Task<(string Id, FlutterwaveRefundStatus Status)> RefundCoreAsync(
        string gatewayOrderId,
        long amountMinor,
        string? currencyNumeric,
        string? recordedTransactionId,
        string? refundId,
        long alreadyRefundedMinor,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amountMinor), amountMinor, "A refund amount must be positive.");
        }

        var requestedId = RecordedTransactionIdOf(recordedTransactionId);
        var currency = CurrencyOf(currencyNumeric);
        var client = CreateClient();
        var (transaction, transactionId) = await VerifiedTransactionAsync(
            client, gatewayOrderId, requestedId, currency, ct);

        // The retry check comes before the paid check: once a transaction is refunded in full, Flutterwave may no
        // longer call it successful, and a retry must still be answered with the refund that happened.
        var history = FlutterwaveRefundLedger.Read(
            await client.ListRefundsAsync(transactionId, ct),
            transactionId,
            currency,
            refundId,
            alreadyRefundedMinor,
            amountMinor);
        if (history.EarlierRefundId is { } earlierId && history.EarlierStatus is { } earlierStatus)
        {
            return (earlierId, earlierStatus);
        }

        if (FlutterwaveTransactionStatusMapper.Paid(transaction, gatewayOrderId, currency) is not { } paid)
        {
            throw new InvalidOperationException(
                "Flutterwave: the transaction has no paid amount that can be refunded.");
        }

        if (history.RefundedMinor + amountMinor > paid.AmountMinor)
        {
            throw new InvalidOperationException(
                "Flutterwave: the refund would be more than the transaction still holds.");
        }

        var created = await client.CreateRefundAsync(
            transactionId, currency, amountMinor, FlutterwaveRefundLedger.CommentFor(refundId), ct);

        // The client only answers a refund that has an id.
        return (created.Id!.Value.ToString(CultureInfo.InvariantCulture), created.Status);
    }

    /// <summary>
    /// Verifies the transaction a refund is about and checks that the answer is the one asked for.
    /// </summary>
    /// <param name="client">The Flutterwave client.</param>
    /// <param name="gatewayOrderId">The <c>tx_ref</c> of the payment.</param>
    /// <param name="requestedId">The transaction id the host recorded, or <see langword="null"/>.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction and its id.</returns>
    /// <exception cref="InvalidOperationException">The transaction is unknown or is not the one asked for.</exception>
    private static async Task<(FlutterwaveTransaction Transaction, long Id)> VerifiedTransactionAsync(
        IFlutterwaveApi client,
        string gatewayOrderId,
        long? requestedId,
        FlutterwaveCurrency currency,
        CancellationToken ct)
    {
        // The id the host recorded names exactly the transaction that was paid; the reference names the latest attempt
        // of that reference, which is all there is for a payment the host recorded no id for.
        var transaction = (requestedId is { } id
                ? await client.FindTransactionByIdAsync(id, ct)
                : await client.FindTransactionAsync(gatewayOrderId, ct))
            ?? throw new InvalidOperationException(
                "Flutterwave: the transaction is unknown, so it cannot be refunded.");
        var transactionId = FlutterwaveTransactionStatusMapper.TransactionIdOf(
                transaction, gatewayOrderId, currency, requestedId)
            ?? throw new InvalidOperationException(
                "Flutterwave: the answer is not for the transaction that was asked for, so it cannot be refunded.");
        return (transaction, transactionId);
    }

    /// <summary>
    /// Finds the id of the transaction whose refunds are read.
    /// </summary>
    /// <param name="client">The Flutterwave client.</param>
    /// <param name="gatewayOrderId">The <c>tx_ref</c> of the payment.</param>
    /// <param name="recordedTransactionId">The transaction id the host recorded, or <see langword="null"/>.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction id.</returns>
    /// <exception cref="InvalidOperationException">The transaction is unknown or is not the one asked for.</exception>
    private static async Task<long> TransactionIdForRefundAsync(
        IFlutterwaveApi client,
        string gatewayOrderId,
        string? recordedTransactionId,
        FlutterwaveCurrency currency,
        CancellationToken ct)
    {
        var requestedId = RecordedTransactionIdOf(recordedTransactionId);
        return (await VerifiedTransactionAsync(client, gatewayOrderId, requestedId, currency, ct)).Id;
    }

    /// <summary>
    /// Builds the result the host tracks for a refund.
    /// </summary>
    /// <param name="refundReference">Flutterwave's refund id.</param>
    /// <param name="status">The status of the refund.</param>
    /// <returns>The result.</returns>
    private static PaymentRefundResult ResultOf(string refundReference, FlutterwaveRefundStatus status)
    {
        return FlutterwaveRefundLedger.StateOf(status) switch
        {
            PaymentRefundState.Completed => PaymentRefundResult.Completed(refundReference),
            PaymentRefundState.Failed => PaymentRefundResult.Failed(refundReference),
            _ => PaymentRefundResult.Pending(refundReference),
        };
    }

    /// <summary>
    /// Reads the transaction id the host recorded. The plugin only ever reported a positive number as a transaction id,
    /// so anything else that is present is not an id of this plugin's and is refused before any call.
    /// </summary>
    /// <param name="recorded">What the host recorded, or <see langword="null"/> for nothing.</param>
    /// <returns>The id, or <see langword="null"/> when the host recorded none.</returns>
    /// <exception cref="InvalidOperationException">The recorded value is not a positive whole number.</exception>
    private static long? RecordedTransactionIdOf(string? recorded)
    {
        if (recorded is null)
        {
            return null;
        }

        return PositiveIdOf(recorded)
            ?? throw new InvalidOperationException(
                "Flutterwave: the recorded transaction id is not one this plugin reported, "
                + "so the payment is not refunded.");
    }

    /// <summary>
    /// Reads an id Flutterwave gave: a positive whole number written with digits only.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The id, or <see langword="null"/> when the text is not one.</returns>
    private static long? PositiveIdOf(string text)
    {
        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id
            : null;
    }

    /// <summary>
    /// Gets the low-level client for the plugin's current settings. A new client is built on every call and is not
    /// cached per credential on purpose: it is only the secret key beside the shared HTTP client, so building one costs
    /// nothing, and reading the key from the settings each time means a key or mode an administrator has just changed
    /// is used by the very next call, never an old one held in memory.
    /// </summary>
    /// <returns>A configured <see cref="IFlutterwaveApi"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The secret key is missing, the mode is not understood, or the key does not belong to the environment of the
    /// mode.
    /// </exception>
    private IFlutterwaveApi CreateClient()
    {
        var mode = ConfiguredMode();
        var secretKey = Require(FlutterwaveConfigKeys.SecretKey);

        // Fail closed before any call: a key must positively belong to the environment of the mode, so a live key is
        // never sent as a test key, a test key never as a live key and a key of unknown origin never anywhere. The
        // message never carries the key.
        if (!FlutterwaveApiKeys.Suits(mode, secretKey))
        {
            throw new InvalidOperationException(
                $"Flutterwave: the '{FlutterwaveConfigKeys.SecretKey}' setting does not match the "
                + $"'{FlutterwaveConfigKeys.Mode}' setting ({mode}): a test key starts with "
                + $"{FlutterwaveApiKeys.TestPrefix} and a live key with {FlutterwaveApiKeys.LivePrefix}.");
        }

        return new FlutterwaveApiClient(_http, new FlutterwaveClientOptions(secretKey), _logger, _pluginHttp);
    }

    /// <summary>
    /// Reads the <c>mode</c> setting; an empty one means test, so a half-configured plugin moves no real money. The
    /// value is matched exactly: it is one of the values the manifest offers, so anything else is a mistake.
    /// </summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting holds something other than <c>test</c> or <c>live</c>.
    /// </exception>
    private FlutterwaveMode ConfiguredMode()
    {
        var raw = GetConfig(FlutterwaveConfigKeys.Mode);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return FlutterwaveMode.Test;
        }

        return raw switch
        {
            TestModeName => FlutterwaveMode.Test,
            LiveModeName => FlutterwaveMode.Live,
            _ => throw new InvalidOperationException(
                $"Flutterwave: the '{FlutterwaveConfigKeys.Mode}' setting must be "
                + $"'{TestModeName}' or '{LiveModeName}'."),
        };
    }

    /// <summary>
    /// Reads the <c>currency</c> setting, defaulting to US dollars. The code is matched exactly, as the manifest offers
    /// it.
    /// </summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting names a currency this plugin does not charge in.
    /// </exception>
    private FlutterwaveCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(FlutterwaveConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw;
        return FlutterwaveCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException($"Flutterwave: '{alpha}' is not a currency this plugin charges in.");
    }

    /// <summary>
    /// Takes the e-mail address sent to Flutterwave as the customer of a payment: the address of the payer that the
    /// host passes in the instruction. A payer without a usable address is refused instead of being recorded under a
    /// shared address, which would run every such payer together as one customer. The address is personal data, so it
    /// is never logged or put in a message.
    /// </summary>
    /// <param name="instruction">The payment being started.</param>
    /// <returns>The e-mail address.</returns>
    /// <exception cref="InvalidOperationException">The instruction carries no usable payer e-mail address.</exception>
    private static string CustomerEmailOf(PaymentInstruction instruction)
    {
        return FlutterwaveCustomerEmails.IsValid(instruction.PayerEmail)
            ? instruction.PayerEmail
            : throw new InvalidOperationException(
                "Flutterwave: the payment carries no valid payer e-mail address, so it is refused.");
    }

    /// <summary>
    /// Lists the currencies this plugin charges in: the configured one first, then those of the
    /// <c>additional_currencies</c> setting.
    /// </summary>
    /// <returns>The currencies, without repeats.</returns>
    /// <exception cref="InvalidOperationException">A currency setting is wrong.</exception>
    private IReadOnlyList<FlutterwaveCurrency> AcceptedCurrencies()
    {
        if (!FlutterwaveCurrencies.TryParseList(GetConfig(FlutterwaveConfigKeys.AdditionalCurrencies), out var more))
        {
            throw new InvalidOperationException(
                $"Flutterwave: the '{FlutterwaveConfigKeys.AdditionalCurrencies}' setting must be a comma separated "
                + "list of known currency codes, each at most once.");
        }

        var configured = ConfiguredCurrency();
        return [configured, .. more.Where(c => c != configured)];
    }

    /// <summary>
    /// Picks the currency of a payment or a refund: the one the host states, when this plugin charges in it, and the
    /// configured one when the host states none.
    /// </summary>
    /// <param name="numeric">The ISO 4217 numeric code the host states; <see langword="null"/> for none.</param>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The host states a currency this plugin does not charge in, or a currency setting is wrong.
    /// </exception>
    private FlutterwaveCurrency CurrencyOf(string? numeric)
    {
        if (numeric is null)
        {
            return ConfiguredCurrency();
        }

        return AcceptedCurrencies().FirstOrDefault(c => string.Equals(c.Numeric, numeric, StringComparison.Ordinal))
            ?? throw new InvalidOperationException(
                "Flutterwave: the currency of the payment is not one this plugin charges in.");
    }

    /// <summary>
    /// Reads the settings that shape the checkout page: the payment methods it offers, its title and its logo. All three
    /// are optional, and an empty one leaves that part to Flutterwave.
    /// </summary>
    /// <returns>The checked settings.</returns>
    /// <exception cref="InvalidOperationException">
    /// The payment methods are not a list of plain names, or the logo is not one https address.
    /// </exception>
    private FlutterwaveCheckoutSettings ConfiguredCheckout()
    {
        if (!FlutterwavePaymentOptions.TryNormalize(GetConfig(FlutterwaveConfigKeys.PaymentOptions), out var options))
        {
            throw new InvalidOperationException(
                $"Flutterwave: the '{FlutterwaveConfigKeys.PaymentOptions}' setting must be a comma separated list of "
                + $"lower case method names, at most {FlutterwavePaymentOptions.MaxOptions}, each without repeats.");
        }

        if (!FlutterwaveLogoUrls.TryNormalize(GetConfig(FlutterwaveConfigKeys.CheckoutLogo), out var logo))
        {
            throw new InvalidOperationException(
                $"Flutterwave: the '{FlutterwaveConfigKeys.CheckoutLogo}' setting must be one https address.");
        }

        var title = GetConfig(FlutterwaveConfigKeys.CheckoutTitle)?.Trim();
        return new FlutterwaveCheckoutSettings(options, string.IsNullOrEmpty(title) ? null : title, logo);
    }

    /// <summary>
    /// Reads a required setting, without the spaces a pasted value often carries, throwing when it is not configured.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting's trimmed value.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or empty.</exception>
    private string Require(string key)
    {
        var value = GetConfig(key)?.Trim();
        return string.IsNullOrEmpty(value)
            ? throw new InvalidOperationException($"Flutterwave: '{key}' setting is required.")
            : value;
    }
}
