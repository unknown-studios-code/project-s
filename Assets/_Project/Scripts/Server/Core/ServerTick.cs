using System;
using FishNet.Managing.Timing;
using ProjectS.Server.Combat;
using ProjectS.Server.Metrics;

namespace ProjectS.Server.Core
{
    /// <summary>
    /// Runs the server's own work of every network tick in its order: the clock of the tick starts, the dead come back, the
    /// characters move, FishNet's RollbackManager records where they stand, the hits land, and the clock stops.
    /// </summary>
    /// <remarks>
    /// FishNet runs the handlers of one event in the order they subscribed, so when this subscribes decides that order.
    /// </remarks>
    internal sealed class ServerTick : IDisposable
    {
        private readonly TimeManager _timeManager;
        private readonly ServerMetrics _metrics;
        private ArenaCombat _combat;

        /// <summary>Starts the clock. Create it before any character spawns: they move on OnTick, after the dead come back.</summary>
        public ServerTick(TimeManager timeManager, ServerMetrics metrics)
        {
            _timeManager = timeManager;
            _metrics = metrics;
            _timeManager.OnPreTick += OnTimeManagerPreTick;
            _timeManager.OnTick += OnTimeManagerTick;
            _timeManager.OnPostTick += OnTimeManagerPostTick;
        }

        /// <summary>Runs the arena's fight on every tick from now on. Call it once the server has started.</summary>
        public void Run(ArenaCombat combat)
        {
            _combat = combat;

            // The RollbackManager subscribes to OnPostTick as the server starts. Subscribing again puts the hits after it: on
            // a tick that is not recorded yet, every rollback would show the targets one tick too far back.
            _timeManager.OnPostTick -= OnTimeManagerPostTick;
            _timeManager.OnPostTick += OnTimeManagerPostTick;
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
