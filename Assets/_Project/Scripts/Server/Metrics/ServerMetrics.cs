using System;
using FishNet.Managing;
using ProjectS.Server.Combat;
using ProjectS.Server.Configuration;
using ProjectS.Server.Core;

namespace ProjectS.Server.Metrics
{
    /// <summary>
    /// Wires the server's metrics for the composition root: the rejection logger every handler logs through, the
    /// collector on the tick, and the /metrics endpoint when the config enables it. A port already in use is logged as
    /// an error and the server runs on without the endpoint; the scraping agent then reports the server as missing.
    /// </summary>
    internal sealed class ServerMetrics : IDisposable
    {
        private readonly MetricsRejectionLogger _rejectionLogger;
        private readonly ServerMetricsCollector _collector;
        private readonly ServerMetricsEndpoint _endpoint;

        /// <param name="traffic">The running totals of the bytes the server sent and received.</param>
        public ServerMetrics(MetricsConfig config, NetworkManager networkManager, ITrafficCounter traffic)
        {
            int ticksPerSecond = networkManager.TimeManager.TickRate;
            _rejectionLogger = new MetricsRejectionLogger(new ConsoleRejectionLogger());
            _collector = new ServerMetricsCollector(
                _rejectionLogger,
                traffic,
                new StopwatchTimestampProvider(),
                ticksPerSecond,
                config.MaxWindowSeconds * ticksPerSecond
            );
            _collector.Initialize(networkManager.ServerManager);

            if (!config.IsEnabled)
            {
                return;
            }

            _endpoint = new ServerMetricsEndpoint(_collector);
            if (!_endpoint.TryStart(config.Port, out string error))
            {
                ServerErrorLogger.LogError(error);
                _endpoint.Dispose();
                _endpoint = null;
            }
        }

        /// <summary>Gets the logger the server's request handlers log rejections through, counted for the metrics.</summary>
        public IRejectionLogger RejectionLogger => _rejectionLogger;

        /// <summary>Counts the hits of <paramref name="combat"/>, once the arena has loaded.</summary>
        public void TrackHits(ArenaCombat combat)
        {
            _collector.TrackHits(combat);
        }

        /// <summary>Marks the start of a tick, before any of its work.</summary>
        public void BeginTick()
        {
            _collector.BeginTick();
        }

        /// <summary>Marks the end of a tick, after all of its work, and publishes what it measured.</summary>
        public void EndTick()
        {
            _collector.EndTick();
        }

        public void Dispose()
        {
            _endpoint?.Dispose();
            _collector.Dispose();
        }
    }
}
