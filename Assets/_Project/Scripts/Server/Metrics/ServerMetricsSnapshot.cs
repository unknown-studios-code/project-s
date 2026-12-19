namespace ProjectS.Server.Metrics
{
    /// <summary>
    /// The server's metrics as the last tick left them, copied on the game thread for the endpoint's thread to
    /// format. Counters run from the server's start. Only aggregates: nothing here names a character, an account or a
    /// connection.
    /// </summary>
    internal readonly struct ServerMetricsSnapshot
    {
        public ServerMetricsSnapshot(
            int tickRateHertz,
            long ticks,
            double tickDurationSecondsSum,
            double tickDurationSecondsMax,
            int players,
            long sentBytes,
            long receivedBytes,
            long hitsLanded,
            long hitsAbsorbed
        )
        {
            TickRateHertz = tickRateHertz;
            Ticks = ticks;
            TickDurationSecondsSum = tickDurationSecondsSum;
            TickDurationSecondsMax = tickDurationSecondsMax;
            Players = players;
            SentBytes = sentBytes;
            ReceivedBytes = receivedBytes;
            HitsLanded = hitsLanded;
            HitsAbsorbed = hitsAbsorbed;
        }

        /// <summary>Gets the tick rate set on the TimeManager, in ticks per second.</summary>
        public int TickRateHertz { get; }

        /// <summary>Gets the ticks run; their rate is the real tick rate.</summary>
        public long Ticks { get; }

        /// <summary>Gets the time spent in all those ticks, in seconds.</summary>
        public double TickDurationSecondsSum { get; }

        /// <summary>Gets the longest tick of the last completed window, in seconds; 0 before the first one ends.</summary>
        public double TickDurationSecondsMax { get; }

        /// <summary>Gets the clients connected at the end of the tick.</summary>
        public int Players { get; }

        public long SentBytes { get; }

        public long ReceivedBytes { get; }

        /// <summary>Gets the hits whose target lost the attack's damage.</summary>
        public long HitsLanded { get; }

        /// <summary>Gets the hits a target's dodge absorbed.</summary>
        public long HitsAbsorbed { get; }
    }
}
