namespace ProjectS.Server.Metrics
{
    /// <summary>
    /// How many requests of one type the server refused for one reason. Both labels are fixed names (MoveRequest,
    /// InputAboveFullSpeed), never an ID, so the number of series stays small.
    /// </summary>
    internal readonly struct RejectionSeries
    {
        public RejectionSeries(string requestType, string reason, long count)
        {
            RequestType = requestType;
            Reason = reason;
            Count = count;
        }

        public string RequestType { get; }

        public string Reason { get; }

        /// <summary>Gets the rejections counted since the server started.</summary>
        public long Count { get; }
    }
}
