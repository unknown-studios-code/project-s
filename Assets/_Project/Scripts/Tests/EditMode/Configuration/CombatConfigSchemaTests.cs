using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProjectS.Server.Configuration;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Configuration
{
    public class CombatConfigSchemaTests
    {
        private const string CommittedFilePath = "Assets/_Project/Data/Server/ServerConfig.json";

        [Test]
        public void TryParse_MissingCombatSection_IsRejectedNamingTheKey()
        {
            // GIVEN
            string text = CommittedTextWithoutCombat();
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            ConfigSchemaAssert.IsRejectedNamingTheKey(isValid, errors, "Combat");
        }

        [TestCase("WindupMilliseconds", 0, "Combat.BasicAttack.WindupMilliseconds")]
        [TestCase("ActiveMilliseconds", 0, "Combat.BasicAttack.ActiveMilliseconds")]
        [TestCase("RecoveryMilliseconds", -1, "Combat.BasicAttack.RecoveryMilliseconds")]
        [TestCase("RespawnMilliseconds", 0, "Combat.RespawnMilliseconds")]
        [TestCase("MaximumRewindMilliseconds", 0, "Combat.MaximumRewindMilliseconds")]
        public void TryParse_DurationNotPositive_IsRejectedNamingTheKey(string field, int value, string key)
        {
            // GIVEN
            string text = CommittedTextWith(field, value);
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            ConfigSchemaAssert.IsRejectedNamingTheKey(isValid, errors, key);
        }

        [Test]
        public void TryParse_CooldownBelowWindupActiveAndRecovery_IsRejectedNamingTheKey()
        {
            // GIVEN
            string text = CommittedTextWith("CooldownMilliseconds", 699);
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            ConfigSchemaAssert.IsRejectedNamingTheKey(isValid, errors, "Combat.BasicAttack.CooldownMilliseconds");
        }

        [Test]
        public void TryParse_CooldownEqualToWindupActiveAndRecovery_IsAccepted()
        {
            // GIVEN
            string text = CommittedTextWith("CooldownMilliseconds", 700);
            var errors = new List<string>();

            // WHEN
            ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(
                errors,
                Is.Empty,
                "A cooldown of exactly 250 + 100 + 350 ms lets the next attack start as the recovery ends."
            );
        }

        [TestCase("MaximumTargets", 0, "Combat.BasicAttack.MaximumTargets")]
        [TestCase("Damage", 0, "Combat.BasicAttack.Damage")]
        [TestCase("ReachMeters", -1, "Combat.BasicAttack.ReachMeters")]
        [TestCase("RadiusMeters", 0, "Combat.BasicAttack.RadiusMeters")]
        [TestCase("HeightMeters", 0, "Combat.BasicAttack.HeightMeters")]
        [TestCase("MaximumHealth", 0, "Combat.MaximumHealth")]
        [TestCase("MaximumAttackRequestsPerSecond", 0, "Combat.MaximumAttackRequestsPerSecond")]
        [TestCase("MaximumRewindMilliseconds", 1001, "Combat.MaximumRewindMilliseconds")]
        public void TryParse_CombatValueOutOfRange_IsRejectedNamingTheKey(string field, int value, string key)
        {
            // GIVEN
            string text = CommittedTextWith(field, value);
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            ConfigSchemaAssert.IsRejectedNamingTheKey(isValid, errors, key);
        }

        // Every combat key appears once in the file, so its name alone finds the value to replace.
        private static string CommittedTextWith(string field, int value)
        {
            string text = File.ReadAllText(CommittedFilePath);
            string replacement = $"\"{field}\": {value.ToString(CultureInfo.InvariantCulture)}";
            return Regex.Replace(text, $"\"{field}\"\\s*:\\s*[^,\\r\\n}}]+", replacement);
        }

        private static string CommittedTextWithoutCombat()
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(File.ReadAllText(CommittedFilePath));
            return "{\"Network\":"
                + JsonUtility.ToJson(config.Network)
                + ",\"Movement\":"
                + JsonUtility.ToJson(config.Movement)
                + "}";
        }
    }
}
