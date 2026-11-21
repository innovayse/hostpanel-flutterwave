using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Application;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain;
using Innovayse.Hostpanel.Plugins.Flutterwave.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Application;

/// <summary>
/// The one place that turns a transaction into the status the host gets: what is paid, what is pending, what is
/// declined and what is only a warning.
/// </summary>
public sealed class FlutterwaveTransactionStatusMapperTests
{
    /// <summary>
    /// The United States dollar, which has two decimals.
    /// </summary>
    private static readonly FlutterwaveCurrency Dollar = FlutterwaveCurrencies.FromAlpha("USD")
        ?? throw new InvalidOperationException("USD is not a currency of the plugin.");

    /// <summary>
    /// A moment inside the sample session.
    /// </summary>
    private static readonly DateTimeOffset Open = FlutterwaveSamples.StartedAt.AddMinutes(1);

    /// <summary>
    /// The first moment the sample session counts as over.
    /// </summary>
    private static readonly DateTimeOffset Over = FlutterwaveSamples.StartedAt.AddMinutes(20);

    /// <summary>
    /// Builds a transaction of the sample reference in dollars.
    /// </summary>
    /// <param name="status">The parsed status.</param>
    /// <param name="amount">The amount, or <see langword="null"/> for none.</param>
    /// <param name="currencyCode">The currency code.</param>
    /// <param name="id">The transaction id, or <see langword="null"/> for none.</param>
    /// <returns>The transaction.</returns>
    private static FlutterwaveTransaction Transaction(
        FlutterwaveTransactionStatus status,
        decimal? amount = 10.5m,
        string? currencyCode = "USD",
        long? id = FlutterwaveSamples.TransactionId)
    {
        return new FlutterwaveTransaction(id, FlutterwaveSamples.Reference, status, currencyCode, amount);
    }

    /// <summary>
    /// Maps a transaction asked about under the sample reference, in dollars.
    /// </summary>
    /// <param name="transaction">The transaction, or <see langword="null"/> when Flutterwave knows none.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The reading.</returns>
    private static FlutterwaveStatusReading Map(FlutterwaveTransaction? transaction, DateTimeOffset now)
    {
        return FlutterwaveTransactionStatusMapper.Map(transaction, FlutterwaveSamples.Reference, Dollar, now);
    }

    /// <summary>
    /// Reads the id a transaction is refunded by, asked about under the sample reference, in dollars.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <returns>The id, or <see langword="null"/> when the transaction is not the one asked for.</returns>
    private static long? IdOf(FlutterwaveTransaction transaction)
    {
        return FlutterwaveTransactionStatusMapper.TransactionIdOf(transaction, FlutterwaveSamples.Reference, Dollar);
    }

    /// <summary>
    /// A successful transaction of the requested reference and currency with a known amount is paid, and the raw status
    /// is the name of the parsed member.
    /// </summary>
    [Fact]
    public void Map_WithASuccessfulTransaction_IsPaid()
    {
        var reading = Map(Transaction(FlutterwaveTransactionStatus.Successful), Open);

        Assert.Equal(GatewayPaymentState.Paid, reading.Status.State);
        Assert.Equal("3091255", reading.Status.TransactionId);
        Assert.Equal("Successful", reading.Status.RawStatus);
        Assert.Equal(1050, reading.Status.AmountMinor);
        Assert.Equal("840", reading.Status.Currency);
        Assert.False(reading.PaidAnswerUnusable);
    }

    /// <summary>
    /// A currency written in another case is not the configured currency, so the success is not credited.
    /// </summary>
    [Fact]
    public void Map_WithTheCurrencyInAnotherCase_IsNotPaid()
    {
        var transaction = Transaction(FlutterwaveTransactionStatus.Successful, currencyCode: "usd");

        var reading = Map(transaction, Open);

        Assert.Equal(GatewayPaymentState.Pending, reading.Status.State);
        Assert.True(reading.PaidAnswerUnusable);
        Assert.Null(IdOf(transaction));
    }

    /// <summary>
    /// A success that is not for the requested reference, or has no amount, is kept pending and flagged, even long
    /// after the session: a success is never declined.
    /// </summary>
    [Fact]
    public void Map_WithAnUntrustedSuccess_IsPendingAndFlaggedWhateverTheAge()
    {
        var other = Transaction(FlutterwaveTransactionStatus.Successful);
        var noAmount = Transaction(FlutterwaveTransactionStatus.Successful, amount: null);

        var wrongReference = FlutterwaveTransactionStatusMapper.Map(other, "hp-OTHER-20261112031500", Dollar, Over);
        var missingAmount = Map(noAmount, Over);

        Assert.Equal(GatewayPaymentState.Pending, wrongReference.Status.State);
        Assert.True(wrongReference.PaidAnswerUnusable);
        Assert.Equal(GatewayPaymentState.Pending, missingAmount.Status.State);
        Assert.True(missingAmount.PaidAnswerUnusable);
    }

    /// <summary>
    /// A failed transaction is pending until the session is over and declined from then on, with no id and no amount.
    /// </summary>
    [Fact]
    public void Map_WithAFailedTransaction_IsPendingUntilTheSessionIsOver()
    {
        var failed = Transaction(FlutterwaveTransactionStatus.Failed);

        var within = Map(failed, Over.AddTicks(-1));
        var after = Map(failed, Over);

        Assert.Equal(GatewayPaymentState.Pending, within.Status.State);
        Assert.Equal(GatewayPaymentState.Declined, after.Status.State);
        Assert.Equal("Failed", after.Status.RawStatus);
        Assert.Null(after.Status.TransactionId);
        Assert.Null(after.Status.AmountMinor);
        Assert.False(after.PaidAnswerUnusable);
    }

    /// <summary>
    /// A transaction in a state this plugin does not know is pending whatever the age of the session.
    /// </summary>
    [Fact]
    public void Map_WithAnUnknownStatus_IsPendingWhateverTheAge()
    {
        var unknown = Transaction(FlutterwaveTransactionStatus.Unknown);

        var reading = Map(unknown, Over.AddDays(9));

        Assert.Equal(GatewayPaymentState.Pending, reading.Status.State);
        Assert.Equal("Unknown", reading.Status.RawStatus);
        Assert.False(reading.PaidAnswerUnusable);
    }

    /// <summary>
    /// A reference with no transaction is pending until the session is over and declined from then on.
    /// </summary>
    [Fact]
    public void Map_WithNoTransaction_IsPendingUntilTheSessionIsOver()
    {
        var within = Map(null, Open);
        var after = Map(null, Over);

        Assert.Equal(GatewayPaymentState.Pending, within.Status.State);
        Assert.Equal(GatewayPaymentState.Declined, after.Status.State);
        Assert.Equal(FlutterwaveTransactionStatusMapper.NotFoundRawStatus, after.Status.RawStatus);
    }

    /// <summary>
    /// A reference that carries no session start is never declined, however long ago it was issued.
    /// </summary>
    [Fact]
    public void Map_WithAReferenceThatCarriesNoStart_NeverDeclines()
    {
        var reading = FlutterwaveTransactionStatusMapper.Map(null, "hp-INV-1001", Dollar, Over.AddYears(5));

        Assert.Equal(GatewayPaymentState.Pending, reading.Status.State);
    }

    /// <summary>
    /// A transaction id has to be positive, and the reference and currency have to match, before a refund may be made
    /// by it.
    /// </summary>
    [Fact]
    public void TransactionIdOf_WithAMatchingTransaction_ReturnsItsId()
    {
        var good = Transaction(FlutterwaveTransactionStatus.Successful);
        var noId = Transaction(FlutterwaveTransactionStatus.Successful, id: null);
        var zeroId = Transaction(FlutterwaveTransactionStatus.Successful, id: 0);
        var euro = Transaction(FlutterwaveTransactionStatus.Successful, currencyCode: "EUR");

        Assert.Equal(3091255, IdOf(good));
        Assert.Null(FlutterwaveTransactionStatusMapper.TransactionIdOf(good, "hp-OTHER-20261112031500", Dollar));
        Assert.Null(IdOf(noId));
        Assert.Null(IdOf(zeroId));
        Assert.Null(IdOf(euro));
    }

    /// <summary>
    /// A transaction asked for by its id has to name that same id, so an answer for another transaction is never
    /// refunded.
    /// </summary>
    [Fact]
    public void TransactionIdOf_WithARequestedId_AcceptsOnlyThatId()
    {
        var transaction = Transaction(FlutterwaveTransactionStatus.Successful);

        var same = FlutterwaveTransactionStatusMapper.TransactionIdOf(
            transaction, FlutterwaveSamples.Reference, Dollar, FlutterwaveSamples.TransactionId);
        var other = FlutterwaveTransactionStatusMapper.TransactionIdOf(
            transaction, FlutterwaveSamples.Reference, Dollar, FlutterwaveSamples.TransactionId + 1);

        Assert.Equal(FlutterwaveSamples.TransactionId, same);
        Assert.Null(other);
    }
}
