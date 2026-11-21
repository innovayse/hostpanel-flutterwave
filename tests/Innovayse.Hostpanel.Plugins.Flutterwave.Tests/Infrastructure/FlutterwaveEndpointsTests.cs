using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Infrastructure;

/// <summary>
/// The paths of the Flutterwave endpoints the plugin calls.
/// </summary>
public sealed class FlutterwaveEndpointsTests
{
    /// <summary>
    /// The path that verifies a transaction by its id carries the id in the invariant form, and no query.
    /// </summary>
    [Fact]
    public void VerifyById_WithAnId_WritesThePathOfThatTransaction()
    {
        Assert.Equal("/v3/transactions/3091255/verify", FlutterwaveEndpoints.VerifyById(3091255));
    }

    /// <summary>
    /// The path that verifies a transaction by its reference escapes the reference, so it can never change the query.
    /// </summary>
    [Fact]
    public void VerifyByReference_WithAReservedCharacter_EscapesIt()
    {
        Assert.Equal(
            "/v3/transactions/verify_by_reference?tx_ref=hp-A%26B",
            FlutterwaveEndpoints.VerifyByReference("hp-A&B"));
    }
}
