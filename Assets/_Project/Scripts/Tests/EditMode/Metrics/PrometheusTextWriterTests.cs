// cspell:words Prometheus
using System;
using System.Globalization;
using NUnit.Framework;
using ProjectS.Server.Metrics;

namespace ProjectS.Tests.EditMode.Metrics
{
    public class PrometheusTextWriterTests
    {
        private static readonly ServerMetricsSnapshot _snapshot = new(
            tickRateHertz: 30,
            ticks: 900,
            tickDurationSecondsSum: 1.5,
            tickDurationSecondsMax: 0.25,
            players: 2,
            sentBytes: 123456,
            receivedBytes: 7890,
            hitsLanded: 10,
            hitsAbsorbed: 2
        );

        private static readonly string[] _expectedLines =
        {
            "# HELP project_s_network_sent_bytes_total Bytes the server sent, all connections together.",
            "# TYPE project_s_network_sent_bytes_total counter",
            "project_s_network_sent_bytes_total 123456",
            "# HELP project_s_network_received_bytes_total Bytes the server received, all connections together.",
            "# TYPE project_s_network_received_bytes_total counter",
            "project_s_network_received_bytes_total 7890",
            "# HELP project_s_players Connected clients.",
            "# TYPE project_s_players gauge",
            "project_s_players 2",
            "# HELP project_s_ticks_total Ticks run; its rate is the real tick rate.",
            "# TYPE project_s_ticks_total counter",
            "project_s_ticks_total 900",
            "# HELP project_s_tick_rate_configured_hertz Tick rate set on the TimeManager.",
            "# TYPE project_s_tick_rate_configured_hertz gauge",
            "project_s_tick_rate_configured_hertz 30",
            "# HELP project_s_tick_duration_seconds Time spent in ticks, from OnPreTick to OnPostTick.",
            "# TYPE project_s_tick_duration_seconds summary",
            "project_s_tick_duration_seconds_sum 1.5",
            "project_s_tick_duration_seconds_count 900",
            "# HELP project_s_tick_duration_seconds_max Longest tick in the last completed window.",
            "# TYPE project_s_tick_duration_seconds_max gauge",
            "project_s_tick_duration_seconds_max 0.25",
            "# HELP project_s_request_rejections_total Requests the server refused, by request and reason.",
            "# TYPE project_s_request_rejections_total counter",
            "project_s_request_rejections_total{request=\"AttackRequest\",reason=\"OnCooldown\"} 3",
            "project_s_request_rejections_total{request=\"MoveRequest\",reason=\"InputAboveFullSpeed\"} 1",
            "# HELP project_s_hits_total Resolved hits, landed or absorbed by the target's dodge.",
            "# TYPE project_s_hits_total counter",
            "project_s_hits_total{outcome=\"landed\"} 10",
            "project_s_hits_total{outcome=\"absorbed\"} 2",
        };

        private static readonly RejectionSeries[] _rejections =
        {
            new("AttackRequest", "OnCooldown", 3),
            new("MoveRequest", "InputAboveFullSpeed", 1),
        };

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
        public void Write_FixedSnapshot_WritesTheExpectedText()
        {
            // GIVEN
            var writer = new PrometheusTextWriter();

            // WHEN
            string text = writer.Write(_snapshot, _rejections).ToString();

            // THEN
            Assert.That(
                text,
                Is.EqualTo(string.Join("\n", _expectedLines) + "\n"),
                "Every metric must keep its name, HELP and TYPE lines and value: the dashboard and alerts read them."
            );
        }

        [Test]
        public void Write_PortugueseCulture_WritesDecimalsWithADot()
        {
            // GIVEN
            var writer = new PrometheusTextWriter();
            CultureInfo.CurrentCulture = new CultureInfo("pt-BR");

            // WHEN
            string text = writer.Write(_snapshot, Array.Empty<RejectionSeries>()).ToString();

            // THEN
            Assert.That(
                text,
                Does.Contain("project_s_tick_duration_seconds_sum 1.5\n"),
                "A pt-BR server must still write 1.5, not 1,5, or the scraper rejects the whole page."
            );
        }

        [Test]
        public void Write_LabelWithQuoteAndBackslash_EscapesThem()
        {
            // GIVEN
            var writer = new PrometheusTextWriter();
            RejectionSeries[] rejections = new[] { new RejectionSeries("Odd\"Request", "Back\\slash", 1) };

            // WHEN
            string text = writer.Write(_snapshot, rejections).ToString();

            // THEN
            Assert.That(
                text,
                Does.Contain("{request=\"Odd\\\"Request\",reason=\"Back\\\\slash\"} 1\n"),
                "A quote or a backslash in a label value must be escaped, or the line breaks the exposition format."
            );
        }
    }
}
