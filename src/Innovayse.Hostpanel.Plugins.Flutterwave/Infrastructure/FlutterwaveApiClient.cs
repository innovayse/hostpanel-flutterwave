using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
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
/// refunds. It turns every failure into a <see cref="FlutterwaveApiException"/> and never logs or reports the secret
/// key or a response body.
/// </summary>
internal sealed class FlutterwaveApiClient : IFlutterwaveApi
{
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
    /// The start of the sentence Flutterwave answers a verification with when it knows no such transaction. It is
    /// compared and never copied.
    /// </summary>
    private const string NoTransactionMessagePrefix = "No transaction was found";

    /// <summary>
    /// The sentence Flutterwave's documentation shows as the answer to a refund list that holds nothing. It is compared
    /// and never copied.
    /// </summary>
    private const string NoRefundsMessage = "Error: Refund Id Not Found";

    /// <summary>
    /// The longest one call to Flutterwave may take before it counts as a transport failure.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How the JSON answers of Flutterwave are read: property names are given on the wire records, and a number that
    /// arrives as text is still a number.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>
    /// HTTP client used for every call to Flutterwave.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The environment and the secret key.
    /// </summary>
    private readonly FlutterwaveClientOptions _options;

    /// <summary>
    /// Structured logger; the key and bodies are never logged.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="options">The environment and secret key.</param>
    /// <param name="logger">Structured logger.</param>
    public FlutterwaveApiClient(HttpClient http, FlutterwaveClientOptions options, ILogger logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="FlutterwaveApiException">Flutterwave refused the call or could not be reached.</exception>
    public async Task<string?> CreatePaymentAsync(
        PaymentInstruction instruction,
        string reference,
        FlutterwaveCurrency currency,
        string customerEmail,
        CancellationToken ct)
    {
        var body = FlutterwaveRequests.CreatePayment(instruction, reference, currency, customerEmail);
        var text = await SendAsync(
            HttpMethod.Post, FlutterwaveEndpoints.Payments, FlutterwaveOperations.CreatePayment, body, ct);
        return Read<FlutterwaveCheckoutWire>(text, FlutterwaveOperations.CreatePayment).Link;
    }

    /// <inheritdoc/>
    /// <exception cref="FlutterwaveApiException">Flutterwave refused the call or could not be reached.</exception>
    public async Task<FlutterwaveTransaction?> FindTransactionAsync(string reference, CancellationToken ct)
    {
        string text;
        try
        {
            text = await SendAsync(
                HttpMethod.Get,
                FlutterwaveEndpoints.VerifyByReference(reference),
                FlutterwaveOperations.VerifyTransaction,
                null,
                ct);
        }
        catch (FlutterwaveApiException ex) when (ex.Kind == FlutterwaveFailureKind.NotFound)
        {
            return null;
        }

        return Read<FlutterwaveTransactionWire>(text, FlutterwaveOperations.VerifyTransaction).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="FlutterwaveApiException">
    /// Flutterwave refused the call or could not be reached, or the refunds spread over more than one page: the list
    /// would then be incomplete, and a retried refund could not be told from a new one.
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
        if (page.Meta?.PageInfo?.TotalPages > 1)
        {
            throw new FlutterwaveApiException(
                FlutterwaveOperations.ListRefunds, FlutterwaveFailureKind.IncompleteRefundList);
        }

        var refunds = page.Data
            ?? throw new FlutterwaveApiException(
                FlutterwaveOperations.ListRefunds, FlutterwaveFailureKind.UnreadableAnswer);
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

        var status = FlutterwaveWire.Parse(refund.Status, FlutterwaveRefundStatus.Unknown);
        if (refund.Id is not { } id || !FlutterwaveRefundLedger.IsAccepted(status))
        {
            _logger.LogWarning(
                "Flutterwave refund of transaction {TransactionId} ended with status {Status}",
                transactionId,
                status);
            throw new FlutterwaveApiException(FlutterwaveOperations.CreateRefund, FlutterwaveFailureKind.RefundNotDone);
        }

        return id.ToString(CultureInfo.InvariantCulture);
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
    /// Flutterwave answered with a failure status, or could not be reached in time.
    /// </exception>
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

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            using var response = await _http.SendAsync(request, timeout.Token);
            var text = await response.Content.ReadAsStringAsync(timeout.Token);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel.
            _logger.LogWarning("Flutterwave {Operation} timed out", operation);
            throw new FlutterwaveApiException(operation, FlutterwaveFailureKind.Transport, innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                "Flutterwave {Operation} could not reach Flutterwave: {Reason}", operation, ex.GetType().Name);
            throw new FlutterwaveApiException(operation, FlutterwaveFailureKind.Transport, innerException: ex);
        }
    }

    /// <summary>
    /// Builds the exception for a failure answer. The body is read only to recognise the two sentences Flutterwave uses
    /// for "nothing there" and is discarded.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The response body text.</param>
    /// <returns>The exception.</returns>
    private FlutterwaveApiException Failure(string operation, HttpStatusCode status, string text)
    {
        string? message = null;
        try
        {
            message = JsonSerializer.Deserialize<FlutterwaveErrorWire>(text, JsonOptions)?.Message;
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        _logger.LogWarning("Flutterwave {Operation} answered HTTP {Status}", operation, (int)status);
        return new FlutterwaveApiException(operation, KindOf(status, message), (int)status);
    }

    /// <summary>
    /// Decides why a failure answer failed. A missing transaction is a 404, or a 400 that says so; an empty refund list
    /// is a 400 that says so; everything else is a refusal.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="message">Flutterwave's sentence, or <see langword="null"/> when the body had none.</param>
    /// <returns>The kind of failure.</returns>
    private static FlutterwaveFailureKind KindOf(HttpStatusCode status, string? message)
    {
        if (status == HttpStatusCode.NotFound)
        {
            return FlutterwaveFailureKind.NotFound;
        }

        if (status == HttpStatusCode.BadRequest && message is not null)
        {
            if (message.StartsWith(NoTransactionMessagePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return FlutterwaveFailureKind.NotFound;
            }

            if (string.Equals(message, NoRefundsMessage, StringComparison.OrdinalIgnoreCase))
            {
                return FlutterwaveFailureKind.NoRefunds;
            }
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
    /// The body is not the JSON the call promises, or its status is not <c>success</c>.
    /// </exception>
    private static FlutterwaveEnvelopeWire<T> ReadEnvelope<T>(string text, string operation)
    {
        FlutterwaveEnvelopeWire<T> envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<FlutterwaveEnvelopeWire<T>>(text, JsonOptions)
                ?? throw new FlutterwaveApiException(operation, FlutterwaveFailureKind.UnreadableAnswer);
        }
        catch (JsonException ex)
        {
            throw new FlutterwaveApiException(operation, FlutterwaveFailureKind.UnreadableAnswer, innerException: ex);
        }

        if (!string.Equals(envelope.Status, SuccessStatus, StringComparison.OrdinalIgnoreCase))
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
