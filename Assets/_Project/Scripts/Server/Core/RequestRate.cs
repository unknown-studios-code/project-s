namespace ProjectS.Server.Core
{
    /// <summary>How many requests of one kind a character may send within a sliding window of ticks.</summary>
    internal readonly struct RequestRate
    {
        /// <param name="maximumRequests">Requests a character may send within one window. Positive.</param>
        /// <param name="windowTicks">Length of the window, in ticks. Positive.</param>
        public RequestRate(int maximumRequests, uint windowTicks)
        {
            MaximumRequests = maximumRequests;
            WindowTicks = windowTicks;
        }

        public int MaximumRequests { get; }

        public uint WindowTicks { get; }
    }
}
