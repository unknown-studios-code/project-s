using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectS.Server.Configuration;
using ProjectS.Shared.Networking;
using ProjectS.Simulation.Characters;

namespace ProjectS.Tests.EditMode.Networking
{
    public class PredictionSettingsBroadcastTests
    {
        private const string CommittedConfigPath = "Assets/_Project/Data/Server/ServerConfig.json";

        [Test]
        public void ToMovementSettings_BroadcastFromTheCommittedConfig_CarriesTheServersSpeed()
        {
            // GIVEN
            ServerConfigParser.TryParse(
                File.ReadAllText(CommittedConfigPath),
                out ServerConfig config,
                new List<string>()
            );
            MovementSettings serverSettings = config.Movement.ToSettings();

            // WHEN
            var clientSettings = new PredictionSettingsBroadcast(serverSettings).ToMovementSettings();

            // THEN
            Assert.That(
                clientSettings.SpeedMetersPerSecond,
                Is.EqualTo(serverSettings.SpeedMetersPerSecond),
                "A client must predict with the running speed the server moves characters at, from ServerConfig.json."
            );
        }
    }
}
