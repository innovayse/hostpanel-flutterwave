using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Support;

/// <summary>
/// The fake Flutterwave: answers canned JSON per method and path and records every request. A route with several
/// replies answers them in order and repeats the last one; a request to a route nobody set up fails the test loudly.
/// </summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    /// <summary>
    /// The queued replies per <c>METHOD path</c> route.
    /// </summary>
    private readonly Dictionary<string, Queue<FakeReply>> _routes = new();

    /// <summary>
    /// Gets every request received, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>
    /// Sets up the reply a route gives; later calls for the same route add to its sequence.
    /// </summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="status">The status to answer.</param>
    /// <param name="body">The JSON body to answer.</param>
    public void Reply(HttpMethod method, string path, HttpStatusCode status, string body)
    {
        Enqueue(method, path, new FakeReply(status, body));
    }

    /// <summary>
    /// Sets up a route that fails the way a broken connection or a timeout does, by throwing instead of answering.
    /// </summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="failure">The exception to throw.</param>
    public void Fail(HttpMethod method, string path, Exception failure)
    {
        Enqueue(method, path, new FakeReply(HttpStatusCode.InternalServerError, string.Empty, failure));
    }

    /// <summary>
    /// Sets up a route with a reply that is more than a status and a body, such as one from another host.
    /// </summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="reply">The reply.</param>
    public void ReplyWith(HttpMethod method, string path, FakeReply reply)
    {
        Enqueue(method, path, reply);
    }

    /// <summary>
    /// Sets up a route whose request waits for its own cancellation, as a server that never answers does.
    /// </summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    public void Hang(HttpMethod method, string path)
    {
        var reply = new FakeReply(
            HttpStatusCode.OK, string.Empty, Interruption: ct => Task.Delay(Timeout.InfiniteTimeSpan, ct));
        Enqueue(method, path, reply);
    }

    /// <summary>
    /// Counts the requests received on a route.
    /// </summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route.</param>
    /// <returns>How many requests came.</returns>
    public int Count(HttpMethod method, string path)
    {
        return Requests.Count(r => r.Method == method && r.Path == path);
    }

    /// <summary>
    /// Answers a request from the canned routes and records it.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canned response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        // A real handler stops for a token that is already cancelled; the fake does the same so cancellation can be
        // tested.
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var headers = request.Headers
            .Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
            .ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new RecordedRequest(request.Method, uri.Host, uri.AbsolutePath, uri.Query, headers, body));

        var key = $"{request.Method} {uri.AbsolutePath}";
        if (!_routes.TryGetValue(key, out var queue))
        {
            throw new InvalidOperationException($"The fake Flutterwave has no reply for {key}.");
        }

        var reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        if (reply.Throws is not null)
        {
            throw reply.Throws;
        }

        if (reply.Interruption is not null)
        {
            await reply.Interruption(cancellationToken);
        }

        HttpContent content = reply.AnnouncesLength
            ? new StringContent(reply.Body, Encoding.UTF8, "application/json")
            : new UnsizedContent(reply.Body);
        return new HttpResponseMessage(reply.Status)
        {
            Content = content,

            // The client of the host fills in the request an answer belongs to; a fake has to do the same.
            RequestMessage = reply.KnowsItsRequest
                ? new HttpRequestMessage(request.Method, reply.FinalUri ?? uri)
                : null,
        };
    }

    /// <summary>
    /// Adds a reply to the sequence of a route.
    /// </summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="reply">The reply.</param>
    private void Enqueue(HttpMethod method, string path, FakeReply reply)
    {
        var key = $"{method} {path}";
        if (!_routes.TryGetValue(key, out var queue))
        {
            queue = new Queue<FakeReply>();
            _routes[key] = queue;
        }

        queue.Enqueue(reply);
    }
}
