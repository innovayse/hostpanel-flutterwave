using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain;

/// <summary>
/// What the refunds Flutterwave already holds for a transaction say about a refund the host asks for.
/// </summary>
/// <param name="EarlierRefundId">
/// The id of the refund the request stands for when it already happened, so a retry answers it instead of making
/// another; null when the request is a new refund.
/// </param>
/// <param name="EarlierStatus">
/// The status of that earlier refund; null when there is none.
/// </param>
/// <param name="RefundedMinor">
/// The money that has gone back, or is on its way, for the transaction, in minor units. A refund that failed is not
/// part of it.
/// </param>
internal sealed record FlutterwaveRefundHistory(string? EarlierRefundId, FlutterwaveRefundStatus? EarlierStatus, Int128 RefundedMinor);
