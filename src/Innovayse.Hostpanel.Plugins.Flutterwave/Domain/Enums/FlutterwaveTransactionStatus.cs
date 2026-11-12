namespace Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;

/// <summary>
/// The status of a Flutterwave transaction as far as this plugin tells them apart. Read with
/// <see cref="FlutterwaveStatusWords.ParseTransaction"/>. Values start at 1.
/// </summary>
internal enum FlutterwaveTransactionStatus
{
    /// <summary>
    /// Any status other than <c>successful</c> and <c>failed</c>: <c>pending</c> and every word Flutterwave adds later.
    /// None of them is final or paid.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// The payment succeeded. It still has to pass the checks that make a paid answer trustworthy.
    /// </summary>
    Successful = 2,

    /// <summary>
    /// The attempt failed. The payer may retry on the same checkout page until the session ends, so a failed
    /// transaction is final only once the session is over.
    /// </summary>
    Failed = 3,
}
