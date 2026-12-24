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

        private const string JumpKey = nameof(ServerConfig.Movement) + "." + nameof(MovementConfig.Jump) + ".";

        // The RollbackManager keeps 1.25 s of collider history and rewinds its interpolation ticks on top of the view,
        // so the view itself stays within a second.
        private const int MaximumRewindLimitMilliseconds = 1000;

        private const string CombatKey = nameof(ServerConfig.Combat) + ".";

        private const string BasicAttackKey = CombatKey + nameof(CombatConfig.BasicAttack) + ".";

        private const string DodgeKey = CombatKey + nameof(CombatConfig.Dodge) + ".";

        private const string MetricsKey = nameof(ServerConfig.Metrics) + ".";

        private const string GreaterThanZero = "greater than 0";

        private const string AtLeastOne = "at least 1";

        public static void Validate(ServerConfig config, ICollection<string> errors)
        {
            ValidateNetwork(config.Network, errors);
            ValidateMovement(config.Movement, errors);
            ValidateJump(config.Movement.Jump, errors);
            ValidateCombat(config.Combat, errors);
            ValidateBasicAttackTimings(config.Combat.BasicAttack, errors);
            ValidateBasicAttackHits(config.Combat.BasicAttack, errors);
            ValidateDodge(config.Combat.Dodge, errors);
            ValidateMetrics(config.Metrics, errors);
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

        private static void ValidateJump(JumpConfig jump, ICollection<string> errors)
        {
            if (jump.HeightMeters <= 0f)
            {
                errors.Add(OutOfRange(JumpKey + nameof(JumpConfig.HeightMeters), jump.HeightMeters, GreaterThanZero));
            }

            AddIfNotPositive(JumpKey + nameof(JumpConfig.AirTimeMilliseconds), jump.AirTimeMilliseconds, errors);
        }

        private static void ValidateCombat(CombatConfig combat, ICollection<string> errors)
        {
            if (combat.MaximumHealth < 1)
            {
                errors.Add(
                    OutOfRange(CombatKey + nameof(CombatConfig.MaximumHealth), combat.MaximumHealth, AtLeastOne)
                );
            }

            if (combat.MaximumRewindMilliseconds is < 1 or > MaximumRewindLimitMilliseconds)
            {
                string key = CombatKey + nameof(CombatConfig.MaximumRewindMilliseconds);
                errors.Add(OutOfRange(key, combat.MaximumRewindMilliseconds, "between 1 and 1000"));
            }

            if (combat.MaximumAttackRequestsPerSecond < 1)
            {
                string key = CombatKey + nameof(CombatConfig.MaximumAttackRequestsPerSecond);
                errors.Add(OutOfRange(key, combat.MaximumAttackRequestsPerSecond, AtLeastOne));
            }

            if (combat.RespawnMilliseconds <= 0)
            {
                string key = CombatKey + nameof(CombatConfig.RespawnMilliseconds);
                errors.Add(OutOfRange(key, combat.RespawnMilliseconds, GreaterThanZero));
            }
        }

        private static void ValidateBasicAttackTimings(BasicAttackConfig attack, ICollection<string> errors)
        {
            AddIfNotPositive(
                BasicAttackKey + nameof(BasicAttackConfig.WindupMilliseconds),
                attack.WindupMilliseconds,
                errors
            );
            AddIfNotPositive(
                BasicAttackKey + nameof(BasicAttackConfig.ActiveMilliseconds),
                attack.ActiveMilliseconds,
                errors
            );
            AddIfNotPositive(
                BasicAttackKey + nameof(BasicAttackConfig.RecoveryMilliseconds),
                attack.RecoveryMilliseconds,
                errors
            );

            // A cooldown shorter than the swing would never apply, since the state check refuses an attack until
            // recovery ends, so such a value is a mistake in the file.
            long swingMilliseconds =
                (long)attack.WindupMilliseconds + attack.ActiveMilliseconds + attack.RecoveryMilliseconds;
            if (attack.CooldownMilliseconds < swingMilliseconds)
            {
                string key = BasicAttackKey + nameof(BasicAttackConfig.CooldownMilliseconds);
                string allowed = FormattableString.Invariant(
                    $"at least {swingMilliseconds}, the windup, active and recovery together"
                );
                errors.Add(OutOfRange(key, attack.CooldownMilliseconds, allowed));
            }
        }

        private static void ValidateBasicAttackHits(BasicAttackConfig attack, ICollection<string> errors)
        {
            if (attack.Damage < 1)
            {
                errors.Add(OutOfRange(BasicAttackKey + nameof(BasicAttackConfig.Damage), attack.Damage, AtLeastOne));
            }

            if (attack.ReachMeters < 0f)
            {
                string key = BasicAttackKey + nameof(BasicAttackConfig.ReachMeters);
                errors.Add(OutOfRange(key, attack.ReachMeters, "0 or more"));
            }

            if (attack.RadiusMeters <= 0f)
            {
                string key = BasicAttackKey + nameof(BasicAttackConfig.RadiusMeters);
                errors.Add(OutOfRange(key, attack.RadiusMeters, GreaterThanZero));
            }

            if (attack.HeightMeters <= 0f)
            {
                string key = BasicAttackKey + nameof(BasicAttackConfig.HeightMeters);
                errors.Add(OutOfRange(key, attack.HeightMeters, GreaterThanZero));
            }

            if (attack.MaximumTargets < 1)
            {
                string key = BasicAttackKey + nameof(BasicAttackConfig.MaximumTargets);
                errors.Add(OutOfRange(key, attack.MaximumTargets, AtLeastOne));
            }
        }

        private static void ValidateDodge(DodgeConfig dodge, ICollection<string> errors)
        {
            AddIfNotPositive(
                DodgeKey + nameof(DodgeConfig.InvulnerabilityMilliseconds),
                dodge.InvulnerabilityMilliseconds,
                errors
            );

            // A window longer than the cooldown would let a second dodge start inside the first one's protection.
            if (dodge.InvulnerabilityMilliseconds > dodge.CooldownMilliseconds)
            {
                string key = DodgeKey + nameof(DodgeConfig.InvulnerabilityMilliseconds);
                string allowed = FormattableString.Invariant(
                    $"at most {dodge.CooldownMilliseconds}, the dodge cooldown"
                );
                errors.Add(OutOfRange(key, dodge.InvulnerabilityMilliseconds, allowed));
            }

            if (dodge.DistanceMeters <= 0f)
            {
                string key = DodgeKey + nameof(DodgeConfig.DistanceMeters);
                errors.Add(OutOfRange(key, dodge.DistanceMeters, GreaterThanZero));
            }
        }

        private static void ValidateMetrics(MetricsConfig metrics, ICollection<string> errors)
        {
            if (metrics.Port is < MinimumPort or > ushort.MaxValue)
            {
                errors.Add(OutOfRange(MetricsKey + nameof(MetricsConfig.Port), metrics.Port, "between 1 and 65535"));
            }

            if (metrics.MaxWindowSeconds < 1)
            {
                string key = MetricsKey + nameof(MetricsConfig.MaxWindowSeconds);
                errors.Add(OutOfRange(key, metrics.MaxWindowSeconds, AtLeastOne));
            }
        }

        private static void AddIfNotPositive(string key, int value, ICollection<string> errors)
        {
            if (value <= 0)
            {
                errors.Add(OutOfRange(key, value, GreaterThanZero));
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
