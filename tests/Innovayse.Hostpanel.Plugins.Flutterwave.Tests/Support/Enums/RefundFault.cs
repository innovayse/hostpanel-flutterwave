namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support.Enums;

/// <summary>
/// Which part of a listed refund a test makes unreadable. Public so a theory can take it as a parameter.
/// </summary>
public enum RefundFault
{
    /// <summary>
    /// The refund names no transaction.
    /// </summary>
    Transaction = 1,

    /// <summary>
    /// The refund has no id.
    /// </summary>
    Id = 2,

    /// <summary>
    /// The refund states no amount.
    /// </summary>
    Amount = 3,

    /// <summary>
    /// The refund states an amount that is not a whole number of minor units.
    /// </summary>
    Fraction = 4,

    /// <summary>
    /// The refund has a status nobody knows.
    /// </summary>
    Status = 5,
}
