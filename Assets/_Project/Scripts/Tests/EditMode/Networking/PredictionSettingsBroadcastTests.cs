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
            MovementSettings serverSettings = config.Movement.ToSettings(ThirtyTicksPerSecond);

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
        public void ToMovementSettings_BroadcastFromTheCommittedConfig_CarriesTheServersJump()
        {
            // GIVEN
            ServerConfig config = LoadCommittedConfig();
            JumpDefinition serverJump = config.Movement.Jump.ToDefinition(ThirtyTicksPerSecond);

            // WHEN
            JumpDefinition clientJump = CreateBroadcast(config).ToMovementSettings().Jump;

            // THEN
            Assert.That(
                (clientJump.HeightMeters, clientJump.AirTimeTicks),
                Is.EqualTo((serverJump.HeightMeters, serverJump.AirTimeTicks)),
                "A client must predict jumps with the height and air time the server moves characters by."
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

        [Test]
        public void ToDodgeDefinition_BroadcastFromTheCommittedConfig_CarriesTheServersDodge()
        {
            // GIVEN
            ServerConfig config = LoadCommittedConfig();
            DodgeDefinition serverDodge = config.Combat.Dodge.ToDefinition(ThirtyTicksPerSecond);

            // WHEN
            var clientDodge = CreateBroadcast(config).ToDodgeDefinition();

            // THEN
            Assert.That(
                (clientDodge.CooldownTicks, clientDodge.InvulnerabilityTicks, clientDodge.DistanceMeters),
                Is.EqualTo((serverDodge.CooldownTicks, serverDodge.InvulnerabilityTicks, serverDodge.DistanceMeters)),
                "A client must predict dodges with the cooldown, invulnerability and dash distance the server decides with."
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
                config.Movement.ToSettings(ThirtyTicksPerSecond),
                config.Combat.BasicAttack.ToTimings(ThirtyTicksPerSecond),
                config.Combat.Dodge.ToDefinition(ThirtyTicksPerSecond)
            );
        }
    }
}
