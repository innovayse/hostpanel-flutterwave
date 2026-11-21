namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

/// <summary>
/// JSON documents shaped like Flutterwave's answers, built from the field names of its Standard, Transactions and
/// Refunds APIs.
/// </summary>
internal static class FlutterwaveSamples
{
    /// <summary>
    /// The order number the samples are issued for.
    /// </summary>
    public const string OrderNumber = "INV-1001";

    /// <summary>
    /// The <c>tx_ref</c> the plugin issues for <see cref="OrderNumber"/> at <see cref="StartedAt"/>; the gateway order
    /// id of the samples.
    /// </summary>
    public const string Reference = "hp-INV-1001-20261112031500";

    /// <summary>
    /// Flutterwave's own transaction id used by the samples.
    /// </summary>
    public const long TransactionId = 3091255;

    /// <summary>
    /// The refund id used by the samples.
    /// </summary>
    public const long RefundId = 8612;

    /// <summary>
    /// The host's refund id the first refund of the tests uses.
    /// </summary>
    public const string HostRefundId = "6f1c2c8e-0d65-4f0a-9d1c-5a1b2c3d4e5f";

    /// <summary>
    /// The comment the plugin writes for <see cref="HostRefundId"/>.
    /// </summary>
    public const string RefundComment = "Hostpanel refund " + HostRefundId;

    /// <summary>
    /// The checkout address of the samples, as Flutterwave writes it.
    /// </summary>
    public const string Link = "https://checkout.flutterwave.com/v3/hosted/pay/flwlnk-01hynrt7cd1fpm6gtef6khn93g";

    /// <summary>
    /// The path that creates a hosted payment.
    /// </summary>
    public const string PaymentsPath = "/v3/payments";

    /// <summary>
    /// The path that verifies a transaction by its reference.
    /// </summary>
    public const string VerifyPath = "/v3/transactions/verify_by_reference";

    /// <summary>
    /// The path that verifies the sample transaction by its id.
    /// </summary>
    public const string VerifyByIdPath = "/v3/transactions/3091255/verify";

    /// <summary>
    /// The path that lists the refunds.
    /// </summary>
    public const string RefundsPath = "/v3/refunds";

    /// <summary>
    /// The path that refunds the sample transaction.
    /// </summary>
    public const string RefundPath = "/v3/transactions/3091255/refund";

    /// <summary>
    /// The time the sample session starts, which the reference of the samples carries.
    /// </summary>
    public static readonly DateTimeOffset StartedAt = new(2026, 11, 12, 3, 15, 0, TimeSpan.Zero);

    /// <summary>
    /// Builds the answer to creating a hosted payment.
    /// </summary>
    /// <param name="link">The checkout address, or <see langword="null"/> for none.</param>
    /// <returns>The JSON.</returns>
    public static string Created(string? link = Link)
    {
        var data = link is null ? "{}" : "{\"link\":\"" + link + "\"}";
        return "{\"status\":\"success\",\"message\":\"Hosted Link\",\"data\":" + data + "}";
    }

    /// <summary>
    /// Builds the answer to verifying a transaction. A null argument leaves that member out of the answer, as
    /// Flutterwave may.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <param name="amount">The amount as a JSON number literal, or <see langword="null"/> for none.</param>
    /// <param name="currency">The alphabetic currency code, or <see langword="null"/> for none.</param>
    /// <param name="reference">The <c>tx_ref</c>, or <see langword="null"/> for none.</param>
    /// <param name="id">The transaction id as a JSON number literal, or <see langword="null"/> for none.</param>
    /// <returns>The JSON.</returns>
    public static string Transaction(
        string status = "successful",
        string? amount = "10.5",
        string? currency = "USD",
        string? reference = Reference,
        string? id = "3091255")
    {
        var data = new List<string>();
        if (id is not null)
        {
            data.Add("\"id\":" + id);
        }

        if (reference is not null)
        {
            data.Add("\"tx_ref\":\"" + reference + "\"");
        }

        data.Add("\"status\":\"" + status + "\"");
        if (currency is not null)
        {
            data.Add("\"currency\":\"" + currency + "\"");
        }

        if (amount is not null)
        {
            data.Add("\"amount\":" + amount);
        }

        return "{\"status\":\"success\",\"message\":\"Transaction fetched successfully\",\"data\":{"
            + string.Join(",", data) + "}}";
    }

    /// <summary>
    /// Builds one refund object as the refund list writes it.
    /// </summary>
    /// <param name="id">The refund id.</param>
    /// <param name="status">The status word.</param>
    /// <param name="amount">The refunded amount as a JSON number literal, or <see langword="null"/> for none.</param>
    /// <param name="transactionId">
    /// The transaction id as a JSON number literal, or <see langword="null"/> for none.
    /// </param>
    /// <param name="comment">The comment, or <see langword="null"/> for a null comment.</param>
    /// <returns>The JSON object.</returns>
    public static string RefundObject(
        long id = RefundId,
        string status = "completed-mpgs",
        string? amount = "2.5",
        string? transactionId = "3091255",
        string? comment = RefundComment)
    {
        var members = new List<string> { "\"id\":" + id, "\"status\":\"" + status + "\"" };
        if (amount is not null)
        {
            members.Add("\"amount_refunded\":" + amount);
        }

        if (transactionId is not null)
        {
            members.Add("\"transaction_id\":" + transactionId);
        }

        members.Add("\"comment\":" + (comment is null ? "null" : "\"" + comment + "\""));
        return "{" + string.Join(",", members) + "}";
    }

    /// <summary>
    /// Builds the answer to listing refunds.
    /// </summary>
    /// <param name="totalPages">How many pages Flutterwave says the whole list spreads over.</param>
    /// <param name="refunds">The refund objects on this page.</param>
    /// <returns>The JSON.</returns>
    public static string RefundList(int totalPages, params string[] refunds)
    {
        return "{\"status\":\"success\",\"message\":\"Refunds fetched\",\"meta\":{\"page_info\":{\"total\":"
            + refunds.Length + ",\"current_page\":1,\"total_pages\":" + totalPages + ",\"page_size\":20}},\"data\":["
            + string.Join(",", refunds) + "]}";
    }

    /// <summary>
    /// Builds the answer to creating a refund.
    /// </summary>
    /// <param name="id">The refund id.</param>
    /// <param name="status">The status word.</param>
    /// <param name="amount">The refunded amount as a JSON number literal.</param>
    /// <returns>The JSON.</returns>
    public static string Refunded(long id = RefundId, string status = "completed", string amount = "2.5")
    {
        return "{\"status\":\"success\",\"message\":\"Transaction refund initiated\",\"data\":{\"id\":" + id
            + ",\"tx_id\":" + TransactionId + ",\"flw_ref\":\"URF_1577867664541_3572735\",\"amount_refunded\":"
            + amount + ",\"status\":\"" + status + "\",\"destination\":\"payment_source\"}}";
    }

    /// <summary>
    /// Pads a JSON document with trailing white space, which JSON allows, up to an exact length.
    /// </summary>
    /// <param name="json">The document.</param>
    /// <param name="length">The length of the result in characters, at least the document's own.</param>
    /// <returns>The padded document.</returns>
    public static string PadTo(string json, int length)
    {
        return json + new string(' ', length - json.Length);
    }

    /// <summary>
    /// Builds the body Flutterwave answers a failed call with.
    /// </summary>
    /// <param name="message">Flutterwave's sentence about the failure.</param>
    /// <returns>The JSON.</returns>
    public static string Error(string message)
    {
        return "{\"status\":\"error\",\"message\":\"" + message + "\",\"data\":null}";
    }
}
