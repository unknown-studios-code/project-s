// cspell:words Prometheus
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ProjectS.Server.Metrics
{
    /// <summary>
    /// Writes a metrics snapshot in the Prometheus text exposition format (version 0.0.4), every metric with its HELP
    /// and TYPE lines. Numbers use the invariant culture, so a pt-BR server still writes 0.5, and label values are
    /// escaped. The text goes into one StringBuilder the writer reuses, and numbers are formatted without allocating.
    /// Runs on the metrics endpoint's thread.
    /// </summary>
    internal sealed class PrometheusTextWriter
    {
        private const int InitialCapacity = 4096;
        private const int NumberCharacters = 32;
        private const string Counter = "counter";
        private const string Gauge = "gauge";
        private const string Summary = "summary";
        private const string SentBytesName = "project_s_network_sent_bytes_total";
        private const string ReceivedBytesName = "project_s_network_received_bytes_total";
        private const string PlayersName = "project_s_players";
        private const string TicksName = "project_s_ticks_total";
        private const string TickRateName = "project_s_tick_rate_configured_hertz";
        private const string TickDurationName = "project_s_tick_duration_seconds";
        private const string TickDurationMaxName = "project_s_tick_duration_seconds_max";
        private const string RejectionsName = "project_s_request_rejections_total";
        private const string HitsName = "project_s_hits_total";

        private readonly StringBuilder _text = new(InitialCapacity);

        /// <summary>Writes the metrics of <paramref name="snapshot"/>, replacing the text of the previous call.</summary>
        /// <param name="rejections">The rejection series published with the snapshot, in a stable order.</param>
        /// <returns>The builder holding the text, which the next call clears and reuses.</returns>
        public StringBuilder Write(ServerMetricsSnapshot snapshot, IReadOnlyList<RejectionSeries> rejections)
        {
            _text.Clear();
            WriteNetwork(snapshot);
            WriteTicks(snapshot);
            WriteRejections(rejections);
            WriteHits(snapshot);
            return _text;
        }

        private void WriteNetwork(ServerMetricsSnapshot snapshot)
        {
            AppendHeader(SentBytesName, "Bytes the server sent, all connections together.", Counter);
            AppendSample(SentBytesName, snapshot.SentBytes);
            AppendHeader(ReceivedBytesName, "Bytes the server received, all connections together.", Counter);
            AppendSample(ReceivedBytesName, snapshot.ReceivedBytes);
            AppendHeader(PlayersName, "Connected clients.", Gauge);
            AppendSample(PlayersName, snapshot.Players);
        }

        private void WriteTicks(ServerMetricsSnapshot snapshot)
        {
            AppendHeader(TicksName, "Ticks run; its rate is the real tick rate.", Counter);
            AppendSample(TicksName, snapshot.Ticks);
            AppendHeader(TickRateName, "Tick rate set on the TimeManager.", Gauge);
            AppendSample(TickRateName, snapshot.TickRateHertz);
            AppendHeader(TickDurationName, "Time spent in ticks, from OnPreTick to OnPostTick.", Summary);
            AppendSample(TickDurationName + "_sum", snapshot.TickDurationSecondsSum);
            AppendSample(TickDurationName + "_count", snapshot.Ticks);
            AppendHeader(TickDurationMaxName, "Longest tick in the last completed window.", Gauge);
            AppendSample(TickDurationMaxName, snapshot.TickDurationSecondsMax);
        }

        private void WriteRejections(IReadOnlyList<RejectionSeries> rejections)
        {
            AppendHeader(RejectionsName, "Requests the server refused, by request and reason.", Counter);

            for (int i = 0; i < rejections.Count; i++)
            {
                RejectionSeries series = rejections[i];
                _text.Append(RejectionsName).Append("{request=\"");
                AppendLabelValue(series.RequestType);
                _text.Append("\",reason=\"");
                AppendLabelValue(series.Reason);
                _text.Append("\"} ");
                AppendNumber(series.Count);
                _text.Append('\n');
            }
        }

        private void WriteHits(ServerMetricsSnapshot snapshot)
        {
            AppendHeader(HitsName, "Resolved hits, landed or absorbed by the target's dodge.", Counter);
            AppendHitSample("landed", snapshot.HitsLanded);
            AppendHitSample("absorbed", snapshot.HitsAbsorbed);
        }

        private void AppendHeader(string name, string help, string type)
        {
            _text.Append("# HELP ").Append(name).Append(' ').Append(help).Append('\n');
            _text.Append("# TYPE ").Append(name).Append(' ').Append(type).Append('\n');
        }

        private void AppendSample(string name, long value)
        {
            _text.Append(name).Append(' ');
            AppendNumber(value);
            _text.Append('\n');
        }

        private void AppendSample(string name, double value)
        {
            _text.Append(name).Append(' ');
            AppendNumber(value);
            _text.Append('\n');
        }

        private void AppendHitSample(string outcome, long count)
        {
            _text.Append(HitsName).Append("{outcome=\"").Append(outcome).Append("\"} ");
            AppendNumber(count);
            _text.Append('\n');
        }

        private void AppendNumber(long value)
        {
            Span<char> digits = stackalloc char[NumberCharacters];
            value.TryFormat(digits, out int written, default, CultureInfo.InvariantCulture);
            _text.Append(digits[..written]);
        }

        // R writes the shortest text that reads back as the same double.
        private void AppendNumber(double value)
        {
            Span<char> digits = stackalloc char[NumberCharacters];
            value.TryFormat(digits, out int written, "R", CultureInfo.InvariantCulture);
            _text.Append(digits[..written]);
        }

        // The exposition format escapes a backslash, a double quote and a line feed inside a label value.
        private void AppendLabelValue(string value)
        {
            foreach (char character in value)
            {
                switch (character)
                {
                    case '\\':
                        _text.Append("\\\\");
                        break;
                    case '"':
                        _text.Append("\\\"");
                        break;
                    case '\n':
                        _text.Append("\\n");
                        break;
                    default:
                        _text.Append(character);
                        break;
                }
            }
        }
    }
}
