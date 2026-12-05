using System;
using System.Collections.Generic;
using ProjectS.Simulation.Characters;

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

        private const string SpeedKey =
            nameof(ServerConfig.Movement) + "." + nameof(MovementConfig.SpeedMetersPerSecond);

        private const string ToleranceKey =
            nameof(ServerConfig.Movement) + "." + nameof(MovementConfig.DisplacementToleranceRatio);

        public static void Validate(ServerConfig config, ICollection<string> errors)
        {
            ValidateNetwork(config.Network, errors);
            ValidateMovement(config.Movement, errors);
        }

        private static void ValidateNetwork(NetworkConfig network, ICollection<string> errors)
        {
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

        private static void ValidateMovement(MovementConfig movement, ICollection<string> errors)
        {
            if (movement.SpeedMetersPerSecond <= 0f)
            {
                errors.Add(OutOfRange(SpeedKey, movement.SpeedMetersPerSecond, "greater than 0"));
            }

            if (movement.DisplacementToleranceRatio < MovementSettings.MinimumDisplacementToleranceRatio)
            {
                errors.Add(OutOfRange(ToleranceKey, movement.DisplacementToleranceRatio, "at least 1"));
            }
        }

        private static string OutOfRange(string key, int value, string allowed)
        {
            return FormattableString.Invariant($"{key} is {value}; it must be {allowed}.");
        }

        private static string OutOfRange(string key, float value, string allowed)
        {
            return FormattableString.Invariant($"{key} is {value}; it must be {allowed}.");
        }
    }
}
