using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProjectS.Server.Configuration;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Configuration
{
    public class MetricsConfigSchemaTests
    {
        private const string CommittedFilePath = "Assets/_Project/Data/Server/ServerConfig.json";

        // The Metrics object holds only numbers and booleans, so it ends at its first closing brace.
        private const string MetricsSectionPattern = @"""Metrics""\s*:\s*\{[^}]*\}";

        [Test]
        public void TryParse_MissingMetricsSection_IsRejectedNamingTheKey()
        {
            // GIVEN
            string text = CommittedTextWithoutMetrics();
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            ConfigSchemaAssert.IsRejectedNamingTheKey(isValid, errors, "Metrics");
        }

        [TestCase(0)]
        [TestCase(65536)]
        public void TryParse_PortOutOfRange_IsRejectedNamingTheKey(int port)
        {
            // GIVEN
            string text = CommittedTextWithMetrics("Port", port);
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            ConfigSchemaAssert.IsRejectedNamingTheKey(isValid, errors, "Metrics.Port");
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void TryParse_WindowShorterThanOneSecond_IsRejectedNamingTheKey(int seconds)
        {
            // GIVEN
            string text = CommittedTextWithMetrics("MaxWindowSeconds", seconds);
            var errors = new List<string>();

            // WHEN
            bool isValid = ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            ConfigSchemaAssert.IsRejectedNamingTheKey(isValid, errors, "Metrics.MaxWindowSeconds");
        }

        [Test]
        public void TryParse_WindowOfOneSecond_IsAccepted()
        {
            // GIVEN
            string text = CommittedTextWithMetrics("MaxWindowSeconds", 1);
            var errors = new List<string>();

            // WHEN
            ServerConfigParser.TryParse(text, out _, errors);

            // THEN
            Assert.That(errors, Is.Empty, "A one-second window keeps the longest tick of every second.");
        }

        // Port is also a key of the Network section, so the value is replaced inside the Metrics object only.
        private static string CommittedTextWithMetrics(string field, int value)
        {
            string text = File.ReadAllText(CommittedFilePath);
            Match metrics = Regex.Match(text, MetricsSectionPattern);
            string replacement = $"\"{field}\": {value.ToString(CultureInfo.InvariantCulture)}";
            string section = Regex.Replace(metrics.Value, $"\"{field}\"\\s*:\\s*[^,\\r\\n}}]+", replacement);
            return text[..metrics.Index] + section + text[(metrics.Index + metrics.Length)..];
        }

        private static string CommittedTextWithoutMetrics()
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(File.ReadAllText(CommittedFilePath));
            return "{\"Network\":"
                + JsonUtility.ToJson(config.Network)
                + ",\"Movement\":"
                + JsonUtility.ToJson(config.Movement)
                + ",\"Combat\":"
                + JsonUtility.ToJson(config.Combat)
                + "}";
        }
    }
}
