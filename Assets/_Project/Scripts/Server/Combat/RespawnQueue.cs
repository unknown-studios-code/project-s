using System.Collections.Generic;
using ProjectS.Shared.Characters;
using Unity.Profiling;

namespace ProjectS.Server.Combat
{
    /// <summary>The dead of the arena, each brought back once the respawn delay has passed, in the order they died.</summary>
    internal sealed class RespawnQueue
    {
        private static readonly ProfilerMarker _respawnMarker = new("RespawnQueue.RespawnDue");

        private readonly Dictionary<CharacterId, CombatantState> _combatants;
        private readonly uint _respawnTicks;
        private readonly CharacterId[] _dead;
        private readonly uint[] _dueTicks;
        private int _count;

        /// <param name="combatants">Everyone in the arena, which <see cref="ArenaCombat"/> keeps.</param>
        /// <param name="respawnTicks">Ticks from a death to the return.</param>
        /// <param name="capacity">Most combatants in the arena at once.</param>
        public RespawnQueue(Dictionary<CharacterId, CombatantState> combatants, uint respawnTicks, int capacity)
        {
            _combatants = combatants;
            _respawnTicks = respawnTicks;
            _dead = new CharacterId[capacity];
            _dueTicks = new uint[capacity];
        }

        /// <summary>Queues the return of a combatant that died on <paramref name="deathTick"/>.</summary>
        public void Add(CombatantState dead, uint deathTick)
        {
            uint respawnTick = deathTick + _respawnTicks;
            dead.RespawnTick = respawnTick;

            // A combatant dies once until its return, so only those that left while dead can fill the queue.
            if (_count == _dead.Length)
            {
                DropDeparted();
            }

            _dead[_count] = dead.Combatant.Id;
            _dueTicks[_count] = respawnTick;
            _count++;
        }

        /// <summary>Brings back everyone whose delay has passed by <paramref name="tick"/>. One that left stays gone.</summary>
        public void RespawnDue(uint tick)
        {
            using (_respawnMarker.Auto())
            {
                int kept = 0;
                for (int i = 0; i < _count; i++)
                {
                    if (_dueTicks[i] > tick)
                    {
                        _dead[kept] = _dead[i];
                        _dueTicks[kept] = _dueTicks[i];
                        kept++;
                    }
                    else if (_combatants.TryGetValue(_dead[i], out CombatantState state))
                    {
                        state.Combatant.Respawn();
                    }
                }

                _count = kept;
            }
        }

        private void DropDeparted()
        {
            int kept = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_combatants.ContainsKey(_dead[i]))
                {
                    _dead[kept] = _dead[i];
                    _dueTicks[kept] = _dueTicks[i];
                    kept++;
                }
            }

            _count = kept;
        }
    }
}
