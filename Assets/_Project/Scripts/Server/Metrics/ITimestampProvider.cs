namespace ProjectS.Server.Metrics
{
    /// <summary>A monotonic clock for measuring how long work takes; it never follows the wall clock.</summary>
    internal interface ITimestampProvider
    {
        /// <summary>Gets how many timestamp units make one second. Positive.</summary>
        public long UnitsPerSecond { get; }

        /// <summary>Reads the clock. Only the difference between two readings means anything.</summary>
        public long GetTimestamp();
    }
}
