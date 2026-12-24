using System;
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

        // The Dodge object holds only numbers, so it ends at its first closing brace.
        private const string DodgeSectionPattern = @"""Dodge""\s*:\s*\{[^}]*\}";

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
            string text = CommittedTextWith("CooldownMilliseconds", GetCommittedSwingMilliseconds() - 1);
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
            string text = CommittedTextWith("CooldownMilliseconds", GetCommittedSwingMilliseconds());
            var errors = new List<string>();

            // WHEN
            ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(
                errors,
                Is.Empty,
                "A cooldown of exactly the windup, active and recovery lets the next attack start as the recovery ends."
            );
        }

        [Test]
        public void TryParse_MissingDodgeSection_IsRejectedNamingTheKey()
        {
            // GIVEN
            string text = Regex.Replace(
                File.ReadAllText(CommittedFilePath),
                DodgeSectionPattern + @",\s*",
                string.Empty
            );
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            ConfigSchemaAssert.IsRejectedNamingTheKey(isValid, errors, "Combat.Dodge");
        }

        [TestCase("InvulnerabilityMilliseconds", "0", "Combat.Dodge.InvulnerabilityMilliseconds")]
        [TestCase("InvulnerabilityMilliseconds", "1001", "Combat.Dodge.InvulnerabilityMilliseconds")]
        [TestCase("DistanceMeters", "0", "Combat.Dodge.DistanceMeters")]
        [TestCase("DistanceMeters", "-1.5", "Combat.Dodge.DistanceMeters")]
        public void TryParse_DodgeValueOutOfRange_IsRejectedNamingTheKey(string field, string value, string key)
        {
            // GIVEN
            string text = CommittedTextWithDodge(field, value);
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            ConfigSchemaAssert.IsRejectedNamingTheKey(isValid, errors, key);
        }

        [Test]
        public void TryParse_InvulnerabilityEqualToTheDodgeCooldown_IsAccepted()
        {
            // GIVEN
            string text = CommittedTextWithDodge("InvulnerabilityMilliseconds", "1000");
            var errors = new List<string>();

            // WHEN
            ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(
                errors,
                Is.Empty,
                "An invulnerability as long as the 1000 ms dodge cooldown lets the next dodge start as it ends."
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

        // Read from the committed file, so tuning the attack does not move the boundary these tests check.
        private static int GetCommittedSwingMilliseconds()
        {
            ServerConfigParser.TryParse(
                File.ReadAllText(CommittedFilePath),
                out ServerConfig config,
                new List<string>()
            );
            BasicAttackConfig attack = config.Combat.BasicAttack;
            return attack.WindupMilliseconds + attack.ActiveMilliseconds + attack.RecoveryMilliseconds;
        }

        // A key's first appearance in the Combat section is the one replaced: Movement.Jump has a HeightMeters of its own,
        // before it. The basic attack comes before the dodge, so a name
        // both sections use (CooldownMilliseconds) reaches the basic attack's; the dodge's go through
        // CommittedTextWithDodge.
        private static string CommittedTextWith(string field, int value)
        {
            string text = File.ReadAllText(CommittedFilePath);
            string replacement = $"\"{field}\": {value.ToString(CultureInfo.InvariantCulture)}";
            int combat = text.IndexOf("\"Combat\"", StringComparison.Ordinal);
            return new Regex(ValuePattern(field)).Replace(text, replacement, 1, combat);
        }

        private static string CommittedTextWithDodge(string field, string value)
        {
            string text = File.ReadAllText(CommittedFilePath);
            Match dodge = Regex.Match(text, DodgeSectionPattern);
            string section = Regex.Replace(dodge.Value, ValuePattern(field), $"\"{field}\": {value}");
            return text[..dodge.Index] + section + text[(dodge.Index + dodge.Length)..];
        }

        private static string ValuePattern(string field)
        {
            return $"\"{field}\"\\s*:\\s*[^,\\r\\n}}]+";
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
