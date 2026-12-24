using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using ProjectS.Server.Configuration;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Configuration
{
    public class ServerConfigSchemaTests
    {
        private const string CommittedFilePath = "Assets/_Project/Data/Server/ServerConfig.json";

        private const string NetworkSection =
            "\"Network\":{{\"Port\":{0},\"MaximumClients\":250,"
            + "\"LatencySimulation\":{{\"IsEnabled\":true,\"RoundTripMilliseconds\":{1}}}}}";

        private const string MovementSection =
            "\"Movement\":{{\"SpeedMetersPerSecond\":{2},\"DisplacementToleranceRatio\":{3},"
            + "\"Jump\":{{\"HeightMeters\":1.2,\"AirTimeMilliseconds\":700}}}}";

        private const string CombatSection =
            "\"Combat\":{{\"BasicAttack\":{{\"WindupMilliseconds\":250,\"ActiveMilliseconds\":100,"
            + "\"RecoveryMilliseconds\":350,\"CooldownMilliseconds\":800,\"Damage\":10,\"ReachMeters\":2,"
            + "\"RadiusMeters\":1,\"HeightMeters\":2,\"MaximumTargets\":5}},"
            + "\"Dodge\":{{\"InvulnerabilityMilliseconds\":350,\"CooldownMilliseconds\":1000,\"DistanceMeters\":4}},"
            + "\"MaximumHealth\":100,"
            + "\"MaximumRewindMilliseconds\":300,\"MaximumAttackRequestsPerSecond\":5,\"RespawnMilliseconds\":3000}}";

        private const string MetricsSection = "\"Metrics\":{{\"IsEnabled\":true,\"Port\":9464,\"MaxWindowSeconds\":5}}";

        private const string ConfigTemplate =
            "{{" + NetworkSection + "," + MovementSection + "," + CombatSection + "," + MetricsSection + "}}";

        private CultureInfo _originalCulture;

        [SetUp]
        public void SetUp()
        {
            _originalCulture = CultureInfo.CurrentCulture;
        }

        [TearDown]
        public void TearDown()
        {
            CultureInfo.CurrentCulture = _originalCulture;
        }

        [Test]
        public void TryParse_CommittedFile_HasNoErrors()
        {
            // GIVEN
            string text = File.ReadAllText(CommittedFilePath);
            var errors = new List<string>();

            // WHEN
            ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(errors, Is.Empty, "The committed ServerConfig.json must load on a dedicated server.");
        }

        [Test]
        public void ToJson_CommittedFile_WritesTheSameKeysTheFileHas()
        {
            // GIVEN
            string text = File.ReadAllText(CommittedFilePath);
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(text);

            // WHEN
            string roundTrip = JsonUtility.ToJson(config);

            // THEN
            Assert.That(
                JsonKeyPaths.Of(text),
                Is.EquivalentTo(JsonKeyPaths.Of(roundTrip)),
                "Every key in ServerConfig.json must map to a ServerConfig field and every field must have a key: "
                    + "JsonUtility silently ignores an unknown key and leaves a missing one at its default."
            );
        }

        [Test]
        public void TryParse_MissingNetworkSection_IsRejectedNamingTheKey()
        {
            // GIVEN
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse("{}", out _, errors);

            // THEN
            Assert.That(isValid, Is.False, "A config without the Network section must be rejected.");
            Assert.That(errors, Has.Some.StartsWith("Network "), "The error must name the missing Network key.");
        }

        [Test]
        public void TryParse_MissingMovementSection_IsRejectedNamingTheKey()
        {
            // GIVEN
            string text = "{" + string.Format(CultureInfo.InvariantCulture, NetworkSection, 7770, 150) + "}";
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(isValid, Is.False, "A config without the Movement section must be rejected.");
            Assert.That(errors, Has.Some.StartsWith("Movement "), "The error must name the missing Movement key.");
        }

        [TestCase(0, 150, "Network.Port")]
        [TestCase(65536, 150, "Network.Port")]
        [TestCase(7770, -1, "Network.LatencySimulation.RoundTripMilliseconds")]
        public void TryParse_ValueOutOfRange_IsRejectedNamingTheKey(int port, int roundTripMilliseconds, string key)
        {
            // GIVEN
            string text = ConfigText(port, roundTripMilliseconds);
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(isValid, Is.False, $"{key} out of range must reject the config.");
            Assert.That(errors, Has.Some.StartsWith(key + " "), $"The error must name {key}.");
        }

        [TestCase(0f, 1.1f, "Movement.SpeedMetersPerSecond")]
        [TestCase(-1f, 1.1f, "Movement.SpeedMetersPerSecond")]
        [TestCase(5f, 0.99f, "Movement.DisplacementToleranceRatio")]
        public void TryParse_MovementValueOutOfRange_IsRejectedNamingTheKey(
            float speedMetersPerSecond,
            float displacementToleranceRatio,
            string key
        )
        {
            // GIVEN
            string text = ConfigText(
                speedMetersPerSecond: speedMetersPerSecond,
                displacementToleranceRatio: displacementToleranceRatio
            );
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(isValid, Is.False, $"{key} out of range must reject the config.");
            Assert.That(errors, Has.Some.StartsWith(key + " "), $"The error must name {key}.");
        }

        [TestCase("\"HeightMeters\":1.2", "\"HeightMeters\":0", "Movement.Jump.HeightMeters")]
        [TestCase("\"AirTimeMilliseconds\":700", "\"AirTimeMilliseconds\":0", "Movement.Jump.AirTimeMilliseconds")]
        public void TryParse_JumpValueNotPositive_IsRejectedNamingTheKey(string value, string replacement, string key)
        {
            // GIVEN
            string text = ConfigText().Replace(value, replacement);
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(isValid, Is.False, $"{key} of zero must reject the config.");
            Assert.That(errors, Has.Some.StartsWith(key + " "), $"The error must name {key}.");
        }

        [Test]
        public void TryParse_ToleranceOfExactlyOne_IsAccepted()
        {
            // GIVEN
            string text = ConfigText(displacementToleranceRatio: 1f);
            var errors = new List<string>();

            // WHEN
            ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(errors, Is.Empty, "A tolerance of 1 lets a tick move exactly as far as the speed allows.");
        }

        [Test]
        public void TryParse_UnknownKey_IsRejectedNamingTheKey()
        {
            // GIVEN
            string text = ConfigText(7770, 150).Replace("\"Port\"", "\"Prot\"");
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(isValid, Is.False, "A misspelled key must reject the config instead of reading a default.");
            Assert.That(errors, Has.Some.StartsWith("Network.Prot "), "The error must name the unknown key.");
        }

        [Test]
        public void TryParse_PortugueseCulture_ReadsTheSameValuesAsInvariant()
        {
            // GIVEN
            string text = File.ReadAllText(CommittedFilePath);
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            ServerConfigParser.TryParse(text, out ServerConfig invariant, new List<string>());
            CultureInfo.CurrentCulture = new CultureInfo("pt-BR");

            // WHEN
            ServerConfigParser.TryParse(text, out ServerConfig portuguese, new List<string>());

            // THEN
            Assert.That(
                portuguese,
                Is.EqualTo(invariant),
                "A pt-BR server must read every value, decimals included, as an invariant-culture server does."
            );
        }

        private static string ConfigText(
            int port = 7770,
            int roundTripMilliseconds = 150,
            float speedMetersPerSecond = 5f,
            float displacementToleranceRatio = 1.1f
        )
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                ConfigTemplate,
                port,
                roundTripMilliseconds,
                speedMetersPerSecond,
                displacementToleranceRatio
            );
        }
    }
}
