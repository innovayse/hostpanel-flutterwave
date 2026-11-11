using System.Net;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

/// <summary>
/// One canned answer of the fake Flutterwave.
/// </summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The JSON body to answer.</param>
/// <param name="Throws">
/// An exception to throw instead of answering, standing for a broken connection or a timeout; <see langword="null"/> to
/// answer.
/// </param>
internal sealed record FakeReply(HttpStatusCode Status, string Body, Exception? Throws = null);
