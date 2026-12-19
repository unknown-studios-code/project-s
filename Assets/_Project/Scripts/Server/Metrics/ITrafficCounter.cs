namespace ProjectS.Server.Metrics
{
    /// <summary>Running totals of the bytes the server sent and received, all connections together.</summary>
    internal interface ITrafficCounter
    {
        /// <summary>Gets the bytes sent to clients since the server started.</summary>
        public long SentBytes { get; }

        /// <summary>Gets the bytes received from clients since the server started.</summary>
        public long ReceivedBytes { get; }
    }
}
