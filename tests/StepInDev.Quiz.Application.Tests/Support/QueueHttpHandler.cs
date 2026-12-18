using System.Net;
using System.Text;

namespace StepInDev.Quiz.Application.Tests.Support;

internal sealed class QueueHttpHandler : HttpMessageHandler
{
    private readonly Queue<(HttpStatusCode Status, string Body)> _responses;

    public QueueHttpHandler(params string[] bodies)
        : this(bodies.Select(body => (HttpStatusCode.OK, body)).ToArray())
    {
    }

    public QueueHttpHandler(params (HttpStatusCode Status, string Body)[] responses)
    {
        _responses = new Queue<(HttpStatusCode Status, string Body)>(responses);
    }

    public int RequestCount { get; private set; }

    public List<string> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        RequestCount++;
        Bodies.Add(request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken));
        if (_responses.Count == 0)
        {
            Assert.Fail("Unexpected extra HTTP request.");
        }

        var (status, body) = _responses.Dequeue();
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
    }
}
