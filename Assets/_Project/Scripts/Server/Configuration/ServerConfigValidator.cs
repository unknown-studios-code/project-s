using System;
using System.Collections.Generic;

namespace ProjectS.Server.Configuration
{
    /// <summary>Checks that every value in the server config is inside the range the server can run with.</summary>
    internal static class ServerConfigValidator
    {
        private const int MinimumPort = 1;
        private const int MinimumClients = 1;

        // FishNet's latency simulator accepts up to a minute of delay.
        private const int MaximumRoundTripMilliseconds = 60000;

        private const string PortKey = nameof(ServerConfig.Network) + "." + nameof(NetworkConfig.Port);

        private const string MaximumClientsKey =
            nameof(ServerConfig.Network) + "." + nameof(NetworkConfig.MaximumClients);

        private const string RoundTripKey =
            nameof(ServerConfig.Network)
            + "."
            + nameof(NetworkConfig.LatencySimulation)
            + "."
            + nameof(LatencySimulationConfig.RoundTripMilliseconds);

        public static void Validate(ServerConfig config, ICollection<string> errors)
        {
            NetworkConfig network = config.Network;

            if (network.Port is < MinimumPort or > ushort.MaxValue)
            {
                errors.Add(OutOfRange(PortKey, network.Port, "between 1 and 65535"));
            }

            if (network.MaximumClients < MinimumClients)
            {
                errors.Add(OutOfRange(MaximumClientsKey, network.MaximumClients, "at least 1"));
            }

            int roundTrip = network.LatencySimulation.RoundTripMilliseconds;
            if (roundTrip is < 0 or > MaximumRoundTripMilliseconds)
            {
                errors.Add(OutOfRange(RoundTripKey, roundTrip, "between 0 and 60000"));
            }
        }

        private static string OutOfRange(string key, int value, string allowed)
        {
            return FormattableString.Invariant($"{key} is {value}; it must be {allowed}.");
        }
    }
}
