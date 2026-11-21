using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Flutterwave.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Flutterwave v3 APIs this plugin uses: hosted payments, transaction verification and
/// refunds. It sends and reads through <see cref="PluginHttp"/>, turns every failure into a
/// <see cref="FlutterwaveApiException"/> and never logs or reports the secret key or a response body.
/// </summary>
internal sealed class FlutterwaveApiClient : IFlutterwaveApi
{
    /// <summary>
    /// The most bytes of an answer that are read. Every answer of the calls this plugin makes is far smaller; a longer
    /// one is refused rather than held in memory.
    /// </summary>
    public const int MaxResponseBytes = 1024 * 1024;

    /// <summary>
    /// The media type of every request body and of the answer this plugin asks for.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The scheme of the secret key.
    /// </summary>
    private const string BearerScheme = "Bearer";

    /// <summary>
    /// The <c>status</c> word of an answer to a call that worked.
    /// </summary>
    private const string SuccessStatus = "success";

    /// <summary>
    /// The longest one call to Flutterwave may take before it counts as a transport failure.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// HTTP client used for every call to Flutterwave.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The secret key.
    /// </summary>
    private readonly FlutterwaveClientOptions _options;

    /// <summary>
    /// Structured logger; the key and bodies are never logged.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The shared HTTP steps, on the clock the request timeout runs on, so a test can drive it.
    /// </summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="options">The secret key.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="pluginHttp">The shared HTTP steps, on the clock the request timeout runs on.</param>
    public FlutterwaveApiClient(
        HttpClient http, FlutterwaveClientOptions options, ILogger logger, PluginHttp pluginHttp)
    {
        _http = http;
        _options = options;
        _logger = logger;
        _pluginHttp = pluginHttp;
    }

    /// <inheritdoc/>
    /// <exception cref="FlutterwaveApiException">Flutterwave refused the call or could not be reached.</exception>
    public async Task<string?> CreatePaymentAsync(
        PaymentInstruction instruction,
        string reference,
        FlutterwaveCurrency currency,
        string customerEmail,
        FlutterwaveCheckoutSettings checkout,
        CancellationToken ct)
    {
        var body = FlutterwaveRequests.CreatePayment(instruction, reference, currency, customerEmail, checkout);
        var text = await SendAsync(
            HttpMethod.Post, FlutterwaveEndpoints.Payments, FlutterwaveOperations.CreatePayment, body, ct);
        return Read<FlutterwaveCheckoutWire>(text, FlutterwaveOperations.CreatePayment).Link;
    }

    /// <inheritdoc/>
    /// <exception cref="FlutterwaveApiException">Flutterwave refused the call or could not be reached.</exception>
    public Task<FlutterwaveTransaction?> FindTransactionAsync(string reference, CancellationToken ct)
    {
        return VerifyAsync(
            FlutterwaveEndpoints.VerifyByReference(reference), FlutterwaveOperations.VerifyTransaction, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="FlutterwaveApiException">Flutterwave refused the call or could not be reached.</exception>
    public Task<FlutterwaveTransaction?> FindTransactionByIdAsync(long transactionId, CancellationToken ct)
    {
        return VerifyAsync(
            FlutterwaveEndpoints.VerifyById(transactionId), FlutterwaveOperations.VerifyTransactionById, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached, or the answer does not say that the list is on one page:
    /// the list would then be incomplete, and a retried refund could not be told from a new one.
    /// </exception>
    public async Task<IReadOnlyList<FlutterwaveRefund>> ListRefundsAsync(long transactionId, CancellationToken ct)
    {
        string text;
        try
        {
            text = await SendAsync(
                HttpMethod.Get,
                FlutterwaveEndpoints.RefundsOf(transactionId),
                FlutterwaveOperations.ListRefunds,
                null,
                ct);
        }
        catch (FlutterwaveApiException ex) when (ex.Kind == FlutterwaveFailureKind.NoRefunds)
        {
            return [];
        }

        var page = ReadEnvelope<IReadOnlyList<FlutterwaveRefundWire>>(text, FlutterwaveOperations.ListRefunds);
        var refunds = page.Data
            ?? throw new FlutterwaveApiException(
                FlutterwaveOperations.ListRefunds, FlutterwaveFailureKind.UnreadableAnswer);

        // An answer that does not state its page count cannot be shown to hold every refund.
        if (page.Meta?.PageInfo?.TotalPages is not { } pages || pages > 1)
        {
            throw new FlutterwaveApiException(
                FlutterwaveOperations.ListRefunds, FlutterwaveFailureKind.IncompleteRefundList);
        }

        return refunds.Select(refund => refund.ToDomain()).ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached, or the refund it created is failed or in a state this
    /// plugin does not know.
    /// </exception>
    public async Task<string> CreateRefundAsync(
        long transactionId,
        FlutterwaveCurrency currency,
        long amountMinor,
        string comment,
        CancellationToken ct)
    {
        var body = FlutterwaveRequests.Refund(currency, amountMinor, comment);
        var text = await SendAsync(
            HttpMethod.Post,
            FlutterwaveEndpoints.RefundOf(transactionId),
            FlutterwaveOperations.CreateRefund,
            body,
            ct);
        var refund = Read<FlutterwaveRefundWire>(text, FlutterwaveOperations.CreateRefund).ToDomain();

        if (refund.Id is not { } id || !FlutterwaveRefundLedger.IsAccepted(refund.Status))
        {
            _logger.LogWarning(
                "Flutterwave refund of transaction {TransactionId} ended with status {Status}",
                transactionId,
                refund.Status);
            throw new FlutterwaveApiException(FlutterwaveOperations.CreateRefund, FlutterwaveFailureKind.RefundNotDone);
        }

        return id.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Verifies a transaction at one of the two verification endpoints and reads what it answers.
    /// </summary>
    /// <param name="path">The path below the host, with its query.</param>
    /// <param name="operation">Which verification this is, so a failure is classified for that endpoint.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction, or <see langword="null"/> when Flutterwave says there is none.</returns>
    /// <exception cref="FlutterwaveApiException">Flutterwave refused the call or could not be reached.</exception>
    private async Task<FlutterwaveTransaction?> VerifyAsync(string path, string operation, CancellationToken ct)
    {
        string text;
        try
        {
            text = await SendAsync(HttpMethod.Get, path, operation, null, ct);
        }
        catch (FlutterwaveApiException ex) when (ex.Kind == FlutterwaveFailureKind.NotFound)
        {
            return null;
        }

        return Read<FlutterwaveTransactionWire>(text, operation).ToDomain();
    }

    /// <summary>
    /// Sends an authorised call and returns the body of a success answer.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the host, with its query.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="ct">
    /// Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.
    /// </param>
    /// <returns>The response body text.</returns>
    /// <exception cref="FlutterwaveApiException">
    /// Flutterwave answered with a failure status, or an answer from another address, or one that is too long, or
    /// could not be reached in time.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> was cancelled.</exception>
    private async Task<string> SendAsync(
        HttpMethod method,
        string path,
        string operation,
        string? jsonBody,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(FlutterwaveEndpoints.BaseAddress + path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, _options.SecretKey);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        var status = 0;
        try
        {
            // The headers only: the body is checked against its limit before a byte of it is read.
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            status = (int)response.StatusCode;
            if (status is >= 300 and < 400)
            {
                throw RedirectedAway(operation, status);
            }

            PluginHttp.EnsureFinalHost(response, request.RequestUri!);
            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            if (response.IsSuccessStatusCode)
            {
                return Encoding.UTF8.GetString(bytes);
            }

            throw Failure(operation, response.StatusCode);
        }
        catch (PluginHttpException ex)
        {
            throw Translate(ex, operation, status);
        }
    }

    /// <summary>
    /// Turns a fault of the shared HTTP steps into this plugin's own exception and logs it without the address. The
    /// cause is dropped: its message can name an address or part of a request.
    /// </summary>
    /// <param name="fault">The fault.</param>
    /// <param name="operation">What is being done.</param>
    /// <param name="status">The HTTP status of the answer, or zero when none arrived.</param>
    /// <returns>The exception to throw.</returns>
    private FlutterwaveApiException Translate(PluginHttpException fault, string operation, int status)
    {
        switch (fault.Fault)
        {
            case PluginHttpFault.UnexpectedHost:
                return RedirectedAway(operation, status);
            case PluginHttpFault.TooLarge:
                return new FlutterwaveApiException(operation, FlutterwaveFailureKind.UnreadableAnswer, status);
            case PluginHttpFault.TimedOut:
                _logger.LogWarning("Flutterwave {Operation} timed out", operation);
                return new FlutterwaveApiException(operation, FlutterwaveFailureKind.Transport);
            default:
                _logger.LogWarning(
                    "Flutterwave {Operation} could not reach Flutterwave: {Reason}", operation, fault.Fault);
                return new FlutterwaveApiException(operation, FlutterwaveFailureKind.Transport);
        }
    }

    /// <summary>
    /// Builds the failure for an answer that is a redirect or did not come from the Flutterwave API. The host does not
    /// follow redirects, so such an answer is never read and never believed.
    /// </summary>
    /// <param name="operation">What is being done.</param>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <returns>The exception to throw.</returns>
    private FlutterwaveApiException RedirectedAway(string operation, int status)
    {
        _logger.LogWarning("Flutterwave {Operation} was not answered by the Flutterwave API directly", operation);
        return new FlutterwaveApiException(operation, FlutterwaveFailureKind.RedirectedAway, status);
    }

    /// <summary>
    /// Builds the exception for a failure answer. The body is never read: the kind of failure comes from the operation
    /// and the HTTP status alone, because Flutterwave sends no error code, only a sentence that is free to change.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The exception.</returns>
    private FlutterwaveApiException Failure(string operation, HttpStatusCode status)
    {
        _logger.LogWarning("Flutterwave {Operation} answered HTTP {Status}", operation, (int)status);
        return new FlutterwaveApiException(operation, KindOf(operation, status), (int)status);
    }

    /// <summary>
    /// Decides why a failure answer failed. A 404 means nothing is there. A 400 is Flutterwave's answer for a transaction
    /// or a refund list it holds nothing for, and the plugin only sends requests it built itself, so on verifying by
    /// reference and on listing refunds it is read as "nothing there" too and on every other operation, verifying by
    /// id included, as a refusal. A 429 and a 5xx are told
    /// apart because the call may be repeated later; everything else is a refusal.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The kind of failure.</returns>
    private static FlutterwaveFailureKind KindOf(string operation, HttpStatusCode status)
    {
        if (status == HttpStatusCode.NotFound)
        {
            return FlutterwaveFailureKind.NotFound;
        }

        if (status == HttpStatusCode.TooManyRequests)
        {
            return FlutterwaveFailureKind.RateLimited;
        }

        if ((int)status >= (int)HttpStatusCode.InternalServerError)
        {
            return FlutterwaveFailureKind.ServerError;
        }

        if (status == HttpStatusCode.BadRequest)
        {
            return operation switch
            {
                FlutterwaveOperations.VerifyTransaction => FlutterwaveFailureKind.NotFound,
                FlutterwaveOperations.ListRefunds => FlutterwaveFailureKind.NoRefunds,
                _ => FlutterwaveFailureKind.Refused,
            };
        }

        return FlutterwaveFailureKind.Refused;
    }

    /// <summary>
    /// Reads a success body into its envelope and checks that Flutterwave called the call a success.
    /// </summary>
    /// <typeparam name="T">The wire shape of the <c>data</c> member.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The envelope.</returns>
    /// <exception cref="FlutterwaveApiException">
    /// The body is not the JSON the call promises, or its status is not exactly <c>success</c>.
    /// </exception>
    private static FlutterwaveEnvelopeWire<T> ReadEnvelope<T>(string text, string operation)
    {
        FlutterwaveEnvelopeWire<T> envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<FlutterwaveEnvelopeWire<T>>(text)
                ?? throw new FlutterwaveApiException(operation, FlutterwaveFailureKind.UnreadableAnswer);
        }
        catch (JsonException)
        {
            // The parser's message can quote the body, so it is dropped with the exception.
            throw new FlutterwaveApiException(operation, FlutterwaveFailureKind.UnreadableAnswer);
        }

        if (!string.Equals(envelope.Status, SuccessStatus, StringComparison.Ordinal))
        {
            throw new FlutterwaveApiException(operation, FlutterwaveFailureKind.Refused, (int)HttpStatusCode.OK);
        }

        return envelope;
    }

    /// <summary>
    /// Reads a success body into the resource it carries.
    /// </summary>
    /// <typeparam name="T">The wire record of the resource.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The resource.</returns>
    /// <exception cref="FlutterwaveApiException">
    /// The body is not the JSON the call promises, its status is not <c>success</c> or it has no <c>data</c>.
    /// </exception>
    private static T Read<T>(string text, string operation)
        where T : class
    {
        return ReadEnvelope<T>(text, operation).Data
            ?? throw new FlutterwaveApiException(operation, FlutterwaveFailureKind.UnreadableAnswer);
    }
}
