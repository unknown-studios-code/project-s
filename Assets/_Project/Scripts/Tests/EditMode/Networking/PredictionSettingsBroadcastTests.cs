using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectS.Server.Configuration;
using ProjectS.Shared.Networking;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Networking
{
    public class PredictionSettingsBroadcastTests
    {
        private const string CommittedConfigPath = "Assets/_Project/Data/Server/ServerConfig.json";
        private const int ThirtyTicksPerSecond = 30;

        [Test]
        public void ToMovementSettings_BroadcastFromTheCommittedConfig_CarriesTheServersSpeed()
        {
            // GIVEN
            ServerConfig config = LoadCommittedConfig();
            MovementSettings serverSettings = config.Movement.ToSettings();

            // WHEN
            var clientSettings = CreateBroadcast(config).ToMovementSettings();

            // THEN
            Assert.That(
                clientSettings.SpeedMetersPerSecond,
                Is.EqualTo(serverSettings.SpeedMetersPerSecond),
                "A client must predict with the running speed the server moves characters at, from ServerConfig.json."
            );
        }

        [Test]
        public void ToAttackTimings_BroadcastFromTheCommittedConfig_CarriesTheServersTicks()
        {
            // GIVEN
            ServerConfig config = LoadCommittedConfig();
            AttackTimings serverTimings = config.Combat.BasicAttack.ToTimings(ThirtyTicksPerSecond);

            // WHEN
            var clientTimings = CreateBroadcast(config).ToAttackTimings();

            // THEN
            Assert.That(
                (
                    clientTimings.WindupTicks,
                    clientTimings.ActiveTicks,
                    clientTimings.RecoveryTicks,
                    clientTimings.CooldownTicks
                ),
                Is.EqualTo(
                    (
                        serverTimings.WindupTicks,
                        serverTimings.ActiveTicks,
                        serverTimings.RecoveryTicks,
                        serverTimings.CooldownTicks
                    )
                ),
                "A client must show swings with the windup, active, recovery and cooldown ticks the server decides with."
            );
        }

        private static ServerConfig LoadCommittedConfig()
        {
            ServerConfigParser.TryParse(
                File.ReadAllText(CommittedConfigPath),
                out ServerConfig config,
                new List<string>()
            );
            return config;
        }

        private static PredictionSettingsBroadcast CreateBroadcast(ServerConfig config)
        {
            return new PredictionSettingsBroadcast(
                config.Movement.ToSettings(),
                config.Combat.BasicAttack.ToTimings(ThirtyTicksPerSecond)
            );
        }
    }
}
