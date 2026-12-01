namespace Services.Integration.Tests.Support;

internal sealed class DeferredPeerHandler(PeerHandlerHolder holder) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var peer = holder.Handler
            ?? throw new InvalidOperationException("Peer TestServer handler has not been attached yet.");

        var invoker = new HttpMessageInvoker(peer, disposeHandler: false);
        return invoker.SendAsync(request, cancellationToken);
    }
}
