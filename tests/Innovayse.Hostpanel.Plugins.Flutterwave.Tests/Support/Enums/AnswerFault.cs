namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support.Enums;

/// <summary>
/// Which part of a transaction answer a test makes wrong. Public so a theory can take it as a parameter.
/// </summary>
public enum AnswerFault
{
    /// <summary>
    /// The answer names another <c>tx_ref</c>.
    /// </summary>
    Reference = 1,

    /// <summary>
    /// The answer is in another currency.
    /// </summary>
    Currency = 2,

    /// <summary>
    /// The answer carries no transaction id.
    /// </summary>
    Id = 3,
}
