using System;
using FishNet.Managing;
using FishNet.Managing.Timing;
using ProjectS.Server.Combat;
using ProjectS.Server.Configuration;
using ProjectS.Server.Core;
using UnityEngine;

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
            TimeManager timeManager = networkManager.TimeManager;
            int ticksPerSecond = timeManager.TickRate;
            _rejectionLogger = new MetricsRejectionLogger(new ConsoleRejectionLogger());
            _collector = new ServerMetricsCollector(
                _rejectionLogger,
                traffic,
                new StopwatchTimestampProvider(),
                ticksPerSecond,
                config.MaxWindowSeconds * ticksPerSecond
            );
            _collector.Initialize(timeManager, networkManager.ServerManager);

            if (!config.IsEnabled)
            {
                return;
            }

            _endpoint = new ServerMetricsEndpoint(_collector);
            if (!_endpoint.TryStart(config.Port, out string error))
            {
                Debug.LogError(error);
                _endpoint.Dispose();
                _endpoint = null;
            }
        }

        /// <summary>Gets the logger the server's request handlers log rejections through, counted for the metrics.</summary>
        public IRejectionLogger RejectionLogger => _rejectionLogger;

        /// <summary>Counts the hits <paramref name="hitResolver"/> resolves, once the arena has loaded.</summary>
        public void TrackHits(HitResolver hitResolver)
        {
            _collector.TrackHits(hitResolver);
        }

        public void Dispose()
        {
            _endpoint?.Dispose();
            _collector.Dispose();
        }
    }
}
