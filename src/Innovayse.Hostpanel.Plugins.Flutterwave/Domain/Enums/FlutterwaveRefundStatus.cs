namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

/// <summary>
/// The status of a Flutterwave refund, from the status table of the refunds guide plus <c>failed</c>, which the refund
/// list accepts as a filter. Read with <see cref="FlutterwaveStatusWords.ParseRefund"/>. Values start at 1.
/// </summary>
internal enum FlutterwaveRefundStatus
{
    /// <summary>
    /// A status this plugin does not know. It is never counted as money that went back, and a refund list that holds
    /// one cannot be summed, so no refund is sent on top of it.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// The refund was initiated and waits for disbursement to the payer.
    /// </summary>
    Completed = 2,

    /// <summary>
    /// The refund to the payer's bank account succeeded.
    /// </summary>
    CompletedBankTransfer = 3,

    /// <summary>
    /// The refund to the payer's mobile money wallet succeeded.
    /// </summary>
    CompletedMomo = 4,

    /// <summary>
    /// The card refund succeeded.
    /// </summary>
    CompletedMpgs = 5,

    /// <summary>
    /// The refund was processed offline or by hand.
    /// </summary>
    CompletedOffline = 6,

    /// <summary>
    /// The refund of a pre-authorized card transaction succeeded.
    /// </summary>
    CompletedPreauth = 7,

    /// <summary>
    /// The refund to a mobile money wallet is pending.
    /// </summary>
    PendingMomo = 8,

    /// <summary>
    /// The refund to a bank account is pending.
    /// </summary>
    PendingBankTransfer = 9,

    /// <summary>
    /// The card refund is pending.
    /// </summary>
    PendingMpgs = 10,

    /// <summary>
    /// The refund is being processed.
    /// </summary>
    Processing = 11,

    /// <summary>
    /// The refund failed and no money went back.
    /// </summary>
    Failed = 12,
}
