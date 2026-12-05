using System;
using FishNet.Managing.Transporting;

namespace ProjectS.Server.Metrics
{
    /// <summary>
    /// Counts the bytes the server hands the transport for its clients and the bytes it gets from them, as the
    /// TransportManager's intermediate layer, and passes every message through unchanged. FishNet's own traffic
    /// statistics keep their totals internal and are off in a server build, so the metrics count here. The totals are
    /// FishNet's messages, without the transport's headers, acknowledgements and repeated packets. Lives on the
    /// server-only bootstrap object; FishNet calls it on the main thread.
    /// </summary>
    public sealed class ServerTrafficCounter : IntermediateLayer, ITrafficCounter
    {
        public long SentBytes { get; private set; }

        public long ReceivedBytes { get; private set; }

        public override ArraySegment<byte> HandleIncoming(ArraySegment<byte> src, bool fromServer)
        {
            if (!fromServer)
            {
                ReceivedBytes += src.Count;
            }

            return src;
        }

        public override ArraySegment<byte> HandleOutgoing(ArraySegment<byte> src, bool toServer)
        {
            if (!toServer)
            {
                SentBytes += src.Count;
            }

            return src;
        }
    }
}
