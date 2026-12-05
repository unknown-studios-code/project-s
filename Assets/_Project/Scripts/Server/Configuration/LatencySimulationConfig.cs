using System;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>The Network.LatencySimulation section: the round trip FishNet's latency simulator adds.</summary>
    [Serializable]
    internal struct LatencySimulationConfig
    {
        [Tooltip("True to delay the server's packets with FishNet's latency simulator. Off on a hosted server.")]
        public bool IsEnabled;

        [Tooltip("Round trip the simulator produces, in milliseconds. 0 to 60000; the GDD's combat target is 150.")]
        public int RoundTripMilliseconds;

        /// <summary>Converts the configured round trip into the delay FishNet's simulator takes.</summary>
        /// <param name="tickDeltaSeconds">Length of one network tick, in seconds (TimeManager.TickDelta).</param>
        /// <returns>The simulator latency in milliseconds, never negative.</returns>
        public readonly long ToSimulatorLatencyMilliseconds(double tickDeltaSeconds)
        {
            // FishNet's simulator delays only the packets of the side that runs it. Only the server runs it, so it
            // carries the whole round trip while client packets reach it with no delay. It releases a held packet at
            // its next outgoing tick, and the client's ping counts whole ticks from the tick it sends on to the
            // tick it reads the reply on, so the measured round trip is the simulated delay plus about one tick.
            // At 30 ticks per second a 150 ms round trip becomes 117 ms of simulator latency.
            double latencyMilliseconds = RoundTripMilliseconds - (tickDeltaSeconds * 1000d);
            return Math.Max(0L, (long)Math.Round(latencyMilliseconds, MidpointRounding.AwayFromZero));
        }

        /// <summary>Gets whether the section asks for latency the running build cannot simulate.</summary>
        /// <param name="isDebugBuild">True in the Editor and in a development build (Debug.isDebugBuild).</param>
        /// <returns>True when the simulator is enabled in a release build, whose FishNet transport never runs it.</returns>
        public readonly bool IsIgnoredBy(bool isDebugBuild)
        {
            return IsEnabled && !isDebugBuild;
        }
    }
}
