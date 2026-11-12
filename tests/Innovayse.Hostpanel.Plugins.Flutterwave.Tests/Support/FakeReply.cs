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
/// <param name="Interruption">
/// What happens to the request before it is answered, or <see langword="null"/> for nothing: it waits for the
/// cancellation of the request, as a silent server does.
/// </param>
/// <param name="FinalUri">
/// The address the answer says it came from, as after a redirect, or <see langword="null"/> for the address that was
/// called.
/// </param>
/// <param name="AnnouncesLength">
/// Whether the answer announces the length of its body; <see langword="false"/> answers like a chunked body.
/// </param>
/// <param name="KnowsItsRequest">
/// Whether the answer says which request it answers; <see langword="false"/> leaves that out.
/// </param>
internal sealed record FakeReply(
    HttpStatusCode Status,
    string Body,
    Exception? Throws = null,
    Func<CancellationToken, Task>? Interruption = null,
    Uri? FinalUri = null,
    bool AnnouncesLength = true,
    bool KnowsItsRequest = true);
