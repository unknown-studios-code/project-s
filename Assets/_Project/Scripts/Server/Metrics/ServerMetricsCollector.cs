using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing.Server;
using FishNet.Managing.Timing;
using FishNet.Transporting;
using ProjectS.Server.Combat;
using Unity.Profiling;

namespace ProjectS.Server.Metrics
{
    /// <summary>
    /// Measures the server on the network tick for the metrics endpoint: ticks run and how long each took (from
    /// OnPreTick to OnPostTick), the longest tick of the last completed window, connected players, bytes sent and
    /// received, refused requests and resolved hits. The game thread owns every value; at the end of each tick it
    /// copies them into one snapshot under a lock held only for the copy, and the endpoint's thread copies that
    /// snapshot out under the same lock. Allocates nothing per tick once every rejection series has appeared.
    /// </summary>
    internal sealed class ServerMetricsCollector : IDisposable
    {
        private static readonly ProfilerMarker _endTickMarker = new("ServerMetricsCollector.EndTick");

        private readonly object _publishLock = new();
        private readonly MetricsRejectionLogger _rejections;
        private readonly ITrafficCounter _traffic;
        private readonly ITimestampProvider _clock;
        private readonly int _tickRateHertz;
        private readonly int _windowTicks;
        private readonly double _secondsPerUnit;
        private readonly List<RejectionSeries> _publishedRejections = new();
        private ServerMetricsSnapshot _published;
        private long _tickStartTimestamp;
        private long _ticks;
        private long _tickDurationSum;
        private long _windowLongestTick;
        private long _completedWindowLongestTick;
        private int _windowTickCount;
        private int _players;
        private long _hitsLanded;
        private long _hitsAbsorbed;
        private TimeManager _timeManager;
        private ServerManager _serverManager;
        private HitResolver _hitResolver;

        /// <param name="rejections">The logger every server handler logs its rejections through.</param>
        /// <param name="traffic">The running totals of the bytes the server sent and received.</param>
        /// <param name="clock">The clock each tick is timed with.</param>
        /// <param name="tickRateHertz">The tick rate set on the TimeManager.</param>
        /// <param name="windowTicks">Ticks in the window the longest tick is kept over. Positive.</param>
        public ServerMetricsCollector(
            MetricsRejectionLogger rejections,
            ITrafficCounter traffic,
            ITimestampProvider clock,
            int tickRateHertz,
            int windowTicks
        )
        {
            _rejections = rejections;
            _traffic = traffic;
            _clock = clock;
            _tickRateHertz = tickRateHertz;
            _windowTicks = windowTicks;
            _secondsPerUnit = 1d / clock.UnitsPerSecond;
        }

        /// <summary>Starts timing every tick and counting the clients that connect and leave.</summary>
        public void Initialize(TimeManager timeManager, ServerManager serverManager)
        {
            _timeManager = timeManager;
            _serverManager = serverManager;
            _timeManager.OnPreTick += OnTimeManagerPreTick;
            _timeManager.OnPostTick += OnTimeManagerPostTick;
            _serverManager.OnRemoteConnectionState += OnServerManagerRemoteConnectionState;
        }

        /// <summary>
        /// Counts the hits <paramref name="hitResolver"/> resolves, from the arena's load on. Call it after the
        /// resolver's <see cref="HitResolver.Initialize"/>, so each tick's duration includes the hits it resolved.
        /// </summary>
        public void TrackHits(HitResolver hitResolver)
        {
            _hitResolver = hitResolver;
            _hitResolver.HitResolved += OnHitResolverHitResolved;

            // OnPostTick handlers run in the order they subscribed, and the resolver subscribed after this collector:
            // subscribing again ends the tick after the hits resolve, and publishes them on the tick that resolved them.
            _timeManager.OnPostTick -= OnTimeManagerPostTick;
            _timeManager.OnPostTick += OnTimeManagerPostTick;
        }

        public void Dispose()
        {
            _timeManager.OnPreTick -= OnTimeManagerPreTick;
            _timeManager.OnPostTick -= OnTimeManagerPostTick;
            _serverManager.OnRemoteConnectionState -= OnServerManagerRemoteConnectionState;

            // The arena may never have loaded, so no resolver was tracked.
            if (_hitResolver != null)
            {
                _hitResolver.HitResolved -= OnHitResolverHitResolved;
            }
        }

        /// <summary>Marks the start of a tick, before any of its work.</summary>
        public void BeginTick()
        {
            _tickStartTimestamp = _clock.GetTimestamp();
        }

        /// <summary>Counts the tick that began last, with its duration, and publishes the snapshot.</summary>
        public void EndTick()
        {
            using (_endTickMarker.Auto())
            {
                long duration = _clock.GetTimestamp() - _tickStartTimestamp;
                _ticks++;
                _tickDurationSum += duration;
                KeepLongestTick(duration);
                Publish();
            }
        }

        public void CountConnectionChange(RemoteConnectionState state)
        {
            switch (state)
            {
                case RemoteConnectionState.Started:
                    _players++;
                    break;
                case RemoteConnectionState.Stopped:
                    _players--;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown remote connection state.");
            }
        }

        public void CountHit(HitOutcome outcome)
        {
            switch (outcome)
            {
                case HitOutcome.Landed:
                    _hitsLanded++;
                    break;
                case HitOutcome.AbsorbedByDodge:
                    _hitsAbsorbed++;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown hit outcome.");
            }
        }

        /// <summary>
        /// Copies the snapshot the last tick published, and its rejection series into <paramref name="rejections"/>,
        /// which is cleared first. Safe from any thread, and changes nothing in the collector.
        /// </summary>
        public ServerMetricsSnapshot CopyLatest(List<RejectionSeries> rejections)
        {
            lock (_publishLock)
            {
                rejections.Clear();
                rejections.AddRange(_publishedRejections);
                return _published;
            }
        }

        private void OnTimeManagerPreTick()
        {
            BeginTick();
        }

        private void OnTimeManagerPostTick()
        {
            EndTick();
        }

        private void OnServerManagerRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            CountConnectionChange(args.ConnectionState);
        }

        private void OnHitResolverHitResolved(HitResolution resolution)
        {
            CountHit(resolution.Outcome);
        }

        private void KeepLongestTick(long duration)
        {
            _windowLongestTick = Math.Max(_windowLongestTick, duration);
            _windowTickCount++;

            if (_windowTickCount < _windowTicks)
            {
                return;
            }

            _completedWindowLongestTick = _windowLongestTick;
            _windowLongestTick = 0;
            _windowTickCount = 0;
        }

        private void Publish()
        {
            var snapshot = new ServerMetricsSnapshot(
                _tickRateHertz,
                _ticks,
                _tickDurationSum * _secondsPerUnit,
                _completedWindowLongestTick * _secondsPerUnit,
                _players,
                _traffic.SentBytes,
                _traffic.ReceivedBytes,
                _hitsLanded,
                _hitsAbsorbed
            );

            lock (_publishLock)
            {
                _published = snapshot;
                _rejections.CopySeriesTo(_publishedRejections);
            }
        }
    }
}
