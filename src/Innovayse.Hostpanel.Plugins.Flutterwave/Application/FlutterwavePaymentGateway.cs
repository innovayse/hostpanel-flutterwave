using Hostpanel.Sdk.Base;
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
/// the plugin takes no webhook and trusts nothing the payer's return address carries. It does not implement
/// <see cref="IPaymentCancelPlugin"/>: an unpaid payment link needs no call. Configured from the admin Integrations
/// page through the <c>integration:flutterwave:*</c> settings.
/// </para>
/// </summary>
public sealed class FlutterwavePaymentGateway : PaymentGatewayBase, IPaymentPlugin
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
    /// Initializes the gateway; called by the plugin activator through its public constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public FlutterwavePaymentGateway(
        IConfiguration configuration,
        ILogger<FlutterwavePaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId))
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client. Internal on purpose, so the activator only ever
    /// sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Flutterwave calls.</param>
    internal FlutterwavePaymentGateway(
        IConfiguration configuration,
        ILogger<FlutterwavePaymentGateway> logger,
        HttpClient httpClient)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">
    /// The return address is not an absolute https address, or the order number cannot be used as a reference.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or wrong, or the address Flutterwave returned for the payer is not a Flutterwave page.
    /// </exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri)
            || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var reference = FlutterwaveReferences.ForPayment(instruction.OrderNumber);
        var currency = ConfiguredCurrency();
        var customerEmail = ConfiguredCustomerEmail();
        var link = await CreateClient().CreatePaymentAsync(instruction, reference, currency, customerEmail, ct);

        // The payer is sent to whatever address Flutterwave names; only a Flutterwave page may be handed to the host.
        if (!FlutterwaveCheckoutUrls.IsFlutterwave(link))
        {
            throw new InvalidOperationException(
                "Flutterwave: the checkout address is not a Flutterwave page, so the payer is not sent to it.");
        }

        return new PaymentSession(reference, link);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A payment is paid only when Flutterwave calls it successful and names the requested <c>tx_ref</c>, the
    /// configured currency and a positive amount that is a whole number of minor units; a successful answer that fails
    /// any of these stays pending and a warning is logged. Every other answer is pending too, and a reference
    /// Flutterwave knows no transaction for is never declined: a payment link the payer has not tried yet has no
    /// transaction, so declining it would let the host open a second session while the first can still be paid. An
    /// outage is raised, so the host asks again.
    /// </remarks>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        var currency = ConfiguredCurrency();
        var transaction = await CreateClient().FindTransactionAsync(gatewayOrderId, ct);
        var reading = FlutterwaveTransactionStatusMapper.Map(transaction, gatewayOrderId, currency);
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
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return RefundCoreAsync(gatewayOrderId, amountMinor, null, 0, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Flutterwave has no idempotency key for a refund. The host's <see cref="RefundInstruction.RefundId"/> is written
    /// into the refund's comment, and every call first reads the refunds Flutterwave holds for the transaction: a
    /// refund whose comment names the same id is the earlier try of this refund and is answered instead of making
    /// another; failing that, a refunded total that already covers <see cref="RefundInstruction.AlreadyRefundedMinor"/>
    /// plus this amount means the refund happened. A refund list that cannot be read exactly sends nothing.
    /// </remarks>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // A blank id would protect nothing and match every refund that carries no id, so it is refused before any call.
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        return await RefundCoreAsync(
            instruction.GatewayOrderId,
            instruction.AmountMinor,
            instruction.RefundId,
            instruction.AlreadyRefundedMinor,
            ct);
    }

    /// <summary>
    /// Refunds a paid transaction.
    /// </summary>
    /// <param name="gatewayOrderId">The <c>tx_ref</c> of the payment.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="refundId">
    /// The host's stable refund id, which makes a retry recognise its own refund, or <see langword="null"/> for a call
    /// that cannot be retried safely.
    /// </param>
    /// <param name="alreadyRefundedMinor">What the host has recorded as refunded before this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Flutterwave refund id; the same one on a retry of a refund that happened.</returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">
    /// The transaction is unknown, is not the one asked for, holds no paid amount, would be refunded for more than it
    /// holds, or its refunds cannot be read exactly.
    /// </exception>
    private async Task<string> RefundCoreAsync(
        string gatewayOrderId,
        long amountMinor,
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

        var currency = ConfiguredCurrency();
        var client = CreateClient();
        var transaction = await client.FindTransactionAsync(gatewayOrderId, ct)
            ?? throw new InvalidOperationException(
                "Flutterwave: the transaction is unknown, so it cannot be refunded.");
        var transactionId = FlutterwaveTransactionStatusMapper.TransactionIdOf(transaction, gatewayOrderId, currency)
            ?? throw new InvalidOperationException(
                "Flutterwave: the answer is not for the transaction that was asked for, so it cannot be refunded.");

        // The retry check comes before the paid check: once a transaction is refunded in full, Flutterwave may no
        // longer call it successful, and a retry must still be answered with the refund that happened.
        var history = FlutterwaveRefundLedger.Read(
            await client.ListRefundsAsync(transactionId, ct),
            transactionId,
            currency,
            refundId,
            alreadyRefundedMinor,
            amountMinor);
        if (history.EarlierRefundId is { } earlierId)
        {
            return earlierId;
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

        return await client.CreateRefundAsync(
            transactionId, currency, amountMinor, FlutterwaveRefundLedger.CommentFor(refundId), ct);
    }

    /// <summary>
    /// Gets the low-level client for the plugin's current settings.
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

        return new FlutterwaveApiClient(_http, new FlutterwaveClientOptions(mode, secretKey), _logger);
    }

    /// <summary>
    /// Reads the <c>mode</c> setting; an empty one means test, so a half-configured plugin moves no real money.
    /// </summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting holds something other than <c>test</c> or <c>live</c>.
    /// </exception>
    private FlutterwaveMode ConfiguredMode()
    {
        var raw = GetConfig(FlutterwaveConfigKeys.Mode)?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return FlutterwaveMode.Test;
        }

        return raw.ToLowerInvariant() switch
        {
            TestModeName => FlutterwaveMode.Test,
            LiveModeName => FlutterwaveMode.Live,
            _ => throw new InvalidOperationException(
                $"Flutterwave: the '{FlutterwaveConfigKeys.Mode}' setting must be "
                + $"'{TestModeName}' or '{LiveModeName}'."),
        };
    }

    /// <summary>
    /// Reads the <c>currency</c> setting, defaulting to US dollars.
    /// </summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting names a currency this plugin does not charge in.
    /// </exception>
    private FlutterwaveCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(FlutterwaveConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
        return FlutterwaveCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException($"Flutterwave: '{alpha}' is not a currency this plugin charges in.");
    }

    /// <summary>
    /// Reads the <c>customer_email</c> setting.
    /// </summary>
    /// <returns>The e-mail address sent to Flutterwave as the customer of a payment.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or is not a plain e-mail address.</exception>
    private string ConfiguredCustomerEmail()
    {
        var value = Require(FlutterwaveConfigKeys.CustomerEmail);
        return FlutterwaveCustomerEmails.IsValid(value)
            ? value
            : throw new InvalidOperationException(
                $"Flutterwave: the '{FlutterwaveConfigKeys.CustomerEmail}' setting is not a valid e-mail address.");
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
