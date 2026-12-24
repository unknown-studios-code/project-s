using System;
using FishNet.Managing.Timing;
using ProjectS.Server.Combat;
using ProjectS.Server.Metrics;

namespace ProjectS.Server.Core
{
    /// <summary>
    /// Runs the server's own work of every network tick in its order: the clock of the tick starts, the dead come back, the
    /// characters move, the hits land, and the clock stops.
    /// </summary>
    internal sealed class ServerTick : IDisposable
    {
        private readonly TimeManager _timeManager;
        private readonly ServerMetrics _metrics;
        private ArenaCombat _combat;

        /// <summary>
        /// Starts with the server, before any character spawns: characters move on the same OnTick, FishNet runs its handlers
        /// in the order they subscribed, and the dead must come back before they move.
        /// </summary>
        public ServerTick(TimeManager timeManager, ServerMetrics metrics)
        {
            _timeManager = timeManager;
            _metrics = metrics;
            _timeManager.OnPreTick += OnTimeManagerPreTick;
            _timeManager.OnTick += OnTimeManagerTick;
            _timeManager.OnPostTick += OnTimeManagerPostTick;
        }

        /// <summary>Runs the arena's fight on every tick from now on.</summary>
        public void Run(ArenaCombat combat)
        {
            _combat = combat;
        }

        public void Dispose()
        {
            _timeManager.OnPreTick -= OnTimeManagerPreTick;
            _timeManager.OnTick -= OnTimeManagerTick;
            _timeManager.OnPostTick -= OnTimeManagerPostTick;
        }

        private void OnTimeManagerPreTick()
        {
            _metrics.BeginTick();
        }

        private void OnTimeManagerTick()
        {
            _combat?.StartTick(_timeManager.Tick);
        }

        // FishNet raises OnPostTick before it advances Tick, so this is still the tick the characters just moved on.
        private void OnTimeManagerPostTick()
        {
            _combat?.EndTick(_timeManager.Tick);
            _metrics.EndTick();
        }
    }
}
